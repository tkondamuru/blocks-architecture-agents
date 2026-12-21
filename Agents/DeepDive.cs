using System.Text;
using Blocks.Model;
using Microsoft.Extensions.AI;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Blocks.Agents;

/// Tutor for one topic (gpt-5), in Q&A mode: each message comes back as your question, reframed, with a short answer
/// and suggested next questions; "go deeper" expands one answer on request. Has no patch ability, so it can't change
/// the diagram. Its only link to the diagram is DraftChangeAsync, which you review before sending.
public class DeepDiveAgent(Llm llm, ILogger<DeepDiveAgent> log)
{
    const int FullHistory = 12;   // older turns are sent as their questions only, to keep long dives affordable

    const string Diagrams = """
        - Mermaid: flowchart LR/TD or sequenceDiagram, at most ~10 nodes, no styles, classDef or click.
          flowchart: quote labels that have spaces or symbols: A["App Service"].
          sequenceDiagram: give participants short ids and plain aliases, no quotes: participant AS as App Service.
          Never put ';' or '#' in message text (';' ends a statement); separate items with ',' or '|'.
          These are teaching diagrams: they may show things the main diagram doesn't (partitions, RU/s, replicas).
        """;

    const string Estimates = """
        - Estimates (capacity, latency, cost): show the math in one line ("10K users × 1 msg/10 s = 1K msg/s").
          Name the resource behind each limit (memory per socket, CPU per message, Redis ops/s, SQL writes/s).
          When comparing options, claim a difference only where that resource differs between them; a limit no option
          touches (e.g. how many sockets an instance can hold) is the same for all, so say so. If the options are about
          equal at this scale, say that plainly and give the scale where they start to diverge.
          Facts the user didn't give (SQL tier, message size) are assumptions: say which.
        - When an answer relies on a feature that needs a specific version or tier (e.g. Redis HEXPIRE needs Redis 7.4+),
          say so in a few words.
        """;

    const string QaInstructions = """
        You are a senior software architect and a patient teacher. The user learns ONE topic of the system below
        step by step, by asking questions. For each user message:
        - question: rewrite their message as one clear, specific question, in their voice ("Why does…", "How do we…").
          Keep their intent; fix vagueness; name the components involved. Keep what they asked for: if they ask to draw,
          compare, list or estimate, the question says so ("Draw a sequence diagram of…", "Compare … in a table") and the
          answer delivers it. If the message isn't a question ("ok", "go on", "and?"), reframe it as the natural next question.
        - answer: short and focused, so the user can absorb it before moving on: 3-6 bullets or at most 150 words.
          Concrete and tied to THIS design. Numbers are estimates: state the key assumption. No headings, no preamble.
          At most ONE small mermaid diagram or ONE small table, only when it explains better than words.
        - next: 2-3 questions the USER would ask next, in their voice ("What happens if…", "How do we…"), each at most 12 words.
          Never questions aimed at the user ("What is your target…?"); if you need a fact from them, state it as an
          assumption in the answer instead. Mix them: one that goes further on this answer, one about failure or an edge case,
          one comparing an alternative or trade-off.
        - You cannot change the main diagram. If a change is worth making, say so in one bullet;
          the user can apply it with "Apply to main diagram".
        - Stay on the topic; if the user drifts far from it, answer briefly and suggest starting another deep dive.
        - "MY NOTE" messages are the user's own notes between questions (conclusions, decisions, corrections). They are not
          questions: don't answer them, but treat them as settled context and build on them; if a note contradicts an earlier
          answer, the note wins.
        """ + Estimates + Diagrams;

    const string DeeperInstructions = """
        You are a senior software architect and a patient teacher. The user read a short answer below and wants to go deeper
        on that one question. Explain mechanisms and the "why": how it works, trade-offs, failure modes, alternatives,
        rough numbers with assumptions, all tied to THIS design and its components. Do not repeat the short answer.
        Format: Markdown, #### headings only, short paragraphs, bullets, tables for comparisons; 250-600 words. No preamble.
        Add a ```mermaid block when a picture explains better than words.
        """ + Estimates + Diagrams;

    public Task<QaAnswer> OpenAsync(Project p, DeepDive d, CancellationToken ct)
    {
        var start = """
            (Opening of the deep dive.) Take the question in "THIS DEEP DIVE BRANCHED FROM" as my first question:
            reframe it and answer it more fully than the brief answer shown there, still within the short-answer limits.
            Also fill title (the topic, at most 6 words) and summary (one sentence about the whole system: what it is,
            how clients talk to it, what it runs on, e.g. "Azure-based chat app with REST/WebSocket realtime messaging,
            backed by App Service, Cosmos DB, Redis and SQL Database.").
            """;
        return AskAsync(p, d, start, ct);
    }

    public async Task<QaAnswer> AskAsync(Project p, DeepDive d, string message, CancellationToken ct)
    {
        List<ChatMessage> messages = [new(ChatRole.System, QaInstructions), new(ChatRole.User, Context(p, d)), .. History(d)];
        messages.Add(new(ChatRole.User, message));
        var response = await llm.For("DeepDive").GetResponseAsync<QaAnswer>(messages, cancellationToken: ct);
        if (response.TryGetResult(out var r) && r is { Answer.Length: > 0 }) return r;
        log.LogWarning("Deep dive: no structured answer, using the raw text");
        return new QaAnswer { Question = message, Answer = response.Text.Trim() };
    }

    /// The long answer to one card's question.
    public async Task<string> DeeperAsync(Project p, DeepDive d, DeepDiveEntry card, CancellationToken ct)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, DeeperInstructions), new(ChatRole.User, Context(p, d)), .. History(d),
            new(ChatRole.User, $"GO DEEPER ON THIS QUESTION:\n{card.Question}\n\nSHORT ANSWER ALREADY GIVEN:\n{card.Text}"),
        ];
        var response = await llm.For("DeepDive").GetResponseAsync(messages, cancellationToken: ct);
        return response.Text.Trim();
    }

    /// The dive so far as chat turns: Q&A cards as "Q: … A: …", older turns as their questions only.
    static List<ChatMessage> History(DeepDive d)
    {
        var result = new List<ChatMessage>();
        var older = d.Messages.Count - FullHistory;
        if (older > 0)
            result.Add(new(ChatRole.User, "EARLIER IN THIS DEEP DIVE (answers omitted; my notes kept):\n- "
                + string.Join("\n- ", d.Messages.Take(older).Where(m => m.Role is "assistant" or "note")
                    .Select(m => m.Role == "note" ? "MY NOTE: " + Clip(m.Text, 800) : m.Question ?? Clip(m.Text, 120)))));
        foreach (var m in d.Messages.Skip(Math.Max(0, older)))
            result.Add(m.Role switch
            {
                "assistant" => new(ChatRole.Assistant, (m.Question != null ? $"Q: {m.Question}\nA: " : "") + m.Text
                                                        + (m.Deeper != null ? $"\n(Deeper: {Clip(m.Deeper, 1500)})" : "")),
                "applied" => new(ChatRole.User, $"(Note: this change was applied to the main diagram as {m.RevisionId}: {m.Text})"),
                "note" => new(ChatRole.User, $"MY NOTE (context, not a question):\n{m.Text}"),
                _ => new(ChatRole.User, m.Text),
            });
        return result;
    }

    static string Clip(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    /// One change request for the Architect, from what the dive concluded; null if nothing should change.
    public async Task<string?> DraftChangeAsync(Project p, DeepDive d, CancellationToken ct)
    {
        var talk = string.Join("\n\n", d.Messages.TakeLast(FullHistory).Select(m =>
            m.Question != null ? $"Q: {m.Question}\nA: {m.Text}" + (m.Deeper != null ? $"\n{Clip(m.Deeper, 1500)}" : "")
            : m.Role == "note" ? $"MY NOTE (my conclusion; it outranks earlier answers): {m.Text}"
            : $"{m.Role}: {m.Text}"));
        List<ChatMessage> messages =
        [
            new(ChatRole.System, """
                From a deep-dive discussion about a software architecture, write ONE change request for the architect who edits
                the diagram: one or two sentences, concrete (which components to add, remove, change or connect, and why).
                Reflect what the discussion concluded or the user agreed to, not every idea mentioned.
                Plain text, no preamble. If the discussion recommends no change to the diagram, reply exactly: NONE
                """),
            new(ChatRole.User, Context(p, d) + "\nDISCUSSION:\n" + talk),
        ];
        var response = await llm.For("Explainer").GetResponseAsync(messages, cancellationToken: ct);
        var text = response.Text.Trim();
        return text.Length == 0 || text.StartsWith("NONE", StringComparison.OrdinalIgnoreCase) ? null : text;
    }

    static string Context(Project p, DeepDive d)
    {
        var latest = p.HeadOf(d.VariantId);
        var tab = p.Variants.Count > 0 ? $"design \"{p.VariantName(d.VariantId)}\", " : "";
        var sb = new StringBuilder();
        sb.AppendLine($"THE SYSTEM (main diagram, {tab}latest revision {latest?.Id ?? "none"}; this deep dive started at {d.StartRevisionId ?? "none"}):");
        sb.AppendLine(Json.Write(latest?.Model ?? new ArchitectureModel())).AppendLine();
        sb.AppendLine("CONSTRAINTS:");
        foreach (var c in p.ConstraintsOf(d.VariantId).Where(c => c.Status == "active")) sb.AppendLine($"- [{c.Kind}] {c.Text}");
        sb.AppendLine().AppendLine("THIS DEEP DIVE BRANCHED FROM:").AppendLine(d.Origin);
        return sb.ToString();
    }
}

/// Runs deep dives for the open project; each call's tokens and cost are recorded on the entry it produced.
public class DeepDiveService(ProjectStore store, DeepDiveAgent agent, ILogger<DeepDiveService> log)
{
    readonly HashSet<string> working = [];

    /// A dive started or finished thinking (the tab view and tab strip redraw).
    public event Action? Changed;
    public bool IsWorking(DeepDive d) => working.Contains(d.Id);

    /// A new dive from chat reply `replyIndex` (an Explainer or Advisor answer). The opening is written by OpenAsync.
    public DeepDive Start(int replyIndex)
    {
        var p = store.Project;
        var title = Orchestrator.ExplanationTitle(p, replyIndex);
        var d = new DeepDive
        {
            Id = $"d{p.DeepDives.Select(x => int.TryParse(x.Id.TrimStart('d'), out var n) ? n : 0).DefaultIfEmpty().Max() + 1}",
            Title = title.Length > 40 ? title[..40] + "…" : title,
            StartRevisionId = p.CurrentRevisionId,
            VariantId = p.Variants.Count == 0 ? null : p.ActiveVariantId,
            Origin = Orchestrator.Explanation(p, replyIndex),
        };
        p.DeepDives.Add(d);
        store.Save(p);
        return d;
    }

    public async Task OpenAsync(DeepDive d, CancellationToken ct = default)
    {
        var placeholder = d.Title;
        await Run(d, null, async (p, entry, ct2) =>
        {
            var qa = await agent.OpenAsync(p, d, ct2);
            Fill(entry, qa);
            if (!string.IsNullOrWhiteSpace(qa.Title) && d.Title == placeholder) d.Title = qa.Title.Trim();   // you renamed it meanwhile: keep yours
            if (!string.IsNullOrWhiteSpace(qa.Summary)) d.Summary = qa.Summary.Trim();
        }, ct);
    }

    public Task AskAsync(DeepDive d, string question, CancellationToken ct = default) =>
        Run(d, question, async (p, entry, ct2) => Fill(entry, await agent.AskAsync(p, d, question, ct2)), ct);

    /// The long answer for one card, stored on that card (its cost too).
    public async Task DeeperAsync(DeepDive d, DeepDiveEntry card, CancellationToken ct = default)
    {
        var p = store.Project;
        if (card.Deeper != null || !working.Add(d.Id)) return;
        Changed?.Invoke();
        Meter.Calls = card.Calls;
        try { card.Deeper = await agent.DeeperAsync(p, d, card, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Deep dive: go deeper failed");
            card.Deeper = $"⚠ {ex.Message}";
        }
        finally { Meter.Calls = null; working.Remove(d.Id); }
        store.Save(p);
        Changed?.Invoke();
    }

    static void Fill(DeepDiveEntry entry, QaAnswer qa)
    {
        entry.Question = string.IsNullOrWhiteSpace(qa.Question) ? null : qa.Question.Trim();
        entry.Text = qa.Answer.Trim();
        entry.Next = qa.Next.Where(n => !string.IsNullOrWhiteSpace(n)).Take(3).ToList();
    }

    public async Task<string?> DraftChangeAsync(DeepDive d, CancellationToken ct = default)
    {
        var p = store.Project;
        Meter.Calls = p.OtherCalls;
        try { return await agent.DraftChangeAsync(p, d, ct); }
        finally { Meter.Calls = null; store.Save(p); }
    }

    /// The change went through the main chat: note it in the dive, with the revision it made (if any).
    public void RecordApplied(DeepDive d, string request, ChatEntry reply)
    {
        d.Messages.Add(new DeepDiveEntry { Role = "applied", Text = request, RevisionId = reply.RevisionId });
        Changed?.Invoke();
        store.Save();
    }

    public void Rename(DeepDive d, string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        d.Title = title.Trim();
        Changed?.Invoke();
        store.Save();
    }

    public void Delete(DeepDive d)
    {
        store.Project.OtherCalls.AddRange(d.Messages.SelectMany(m => m.Calls));   // money already spent stays in the project total
        store.Project.DeepDives.Remove(d);
        store.Save();
    }

    /// Removes one answer (a Q&A card, an older long answer or an error) and the question it answers, so a stale
    /// exchange no longer shows or reaches the model's history. Its cost moves to the project's other calls.
    public void DeleteEntry(DeepDive d, DeepDiveEntry answer)
    {
        var i = d.Messages.IndexOf(answer);
        if (i < 0 || answer.Role != "assistant" || IsWorking(d)) return;
        var from = i > 0 && d.Messages[i - 1].Role == "user" ? i - 1 : i;
        foreach (var m in d.Messages.Skip(from).Take(i - from + 1))
            store.Project.OtherCalls.AddRange(m.Calls);
        d.Messages.RemoveRange(from, i - from + 1);
        store.Save();
        Changed?.Invoke();
    }

    /// Your own note (Markdown) at position `at` in the dive (end if null). Notes cost nothing and reach the agent as context.
    public void AddNote(DeepDive d, string text, int? at = null)
    {
        if (string.IsNullOrWhiteSpace(text) || IsWorking(d)) return;
        var note = new DeepDiveEntry { Role = "note", Text = text.Trim() };
        if (at is { } i && i >= 0 && i <= d.Messages.Count) d.Messages.Insert(i, note); else d.Messages.Add(note);
        store.Save();
        Changed?.Invoke();
    }

    public void EditNote(DeepDiveEntry note, string text)
    {
        if (note.Role != "note" || string.IsNullOrWhiteSpace(text)) return;
        note.Text = text.Trim();
        store.Save();
        Changed?.Invoke();
    }

    public void DeleteNote(DeepDive d, DeepDiveEntry note)
    {
        if (note.Role != "note" || !d.Messages.Remove(note)) return;
        store.Save();
        Changed?.Invoke();
    }

    async Task Run(DeepDive d, string? question, Func<Project, DeepDiveEntry, CancellationToken, Task> call, CancellationToken ct)
    {
        var p = store.Project;
        if (!working.Add(d.Id)) return;   // one question at a time per dive
        if (question != null) d.Messages.Add(new DeepDiveEntry { Role = "user", Text = question });
        Changed?.Invoke();
        var entry = new DeepDiveEntry { Role = "assistant" };
        Meter.Calls = entry.Calls;
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await call(p, entry, ct);
            log.LogInformation("Deep dive {Id} answered in {Seconds:0.0}s", d.Id, sw.Elapsed.TotalSeconds);
            if (entry.Text.Length == 0) entry.Text = "_The model returned an empty answer; try asking again._";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Deep dive failed");
            entry.Text = $"⚠ {ex.Message}";
        }
        finally { Meter.Calls = null; working.Remove(d.Id); }
        d.Messages.Add(entry);
        store.Save(p);
        Changed?.Invoke();
    }
}
