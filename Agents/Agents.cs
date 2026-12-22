using System.ClientModel;
using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Text;
using Azure.Identity;
using Blocks.Model;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Blocks.Agents;

/// Lazily builds one Foundry chat client per agent role (Foundry:Deployments:{role}),
/// so the app still runs (import, canvas) before it is configured.
public class Llm(IConfiguration config, ProjectStore store)
{
    public const string LocalOnlyMessage =
        "This project is local-only: nothing is sent to Foundry. Update it with 📁 → ⤒ Update, or turn local-only off in 📁 → ✎.";

    readonly Dictionary<string, IChatClient> clients = [];

    public IChatClient For(string role)
    {
        lock (clients)
            return clients.TryGetValue(role, out var c) ? c : clients[role] = Create(role);
    }

    IChatClient Create(string role)
    {
        var cfg = config.GetSection("Foundry");
        var endpoint = cfg["Endpoint"];
        var deployment = cfg[$"Deployments:{role}"];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deployment))
            throw new InvalidOperationException($"Foundry is not configured. Set Foundry:Endpoint (…/openai/v1/) and Foundry:Deployments:{role} in appsettings.json.");

        var options = new OpenAIClientOptions { Endpoint = new Uri(endpoint) };
#pragma warning disable OPENAI001 // Entra ID token auth on ChatClient is marked experimental
        var chat = string.IsNullOrWhiteSpace(cfg["ApiKey"])
            ? new ChatClient(deployment, new BearerTokenPolicy(new DefaultAzureCredential(), "https://cognitiveservices.azure.com/.default"), options)
            : new ChatClient(deployment, new ApiKeyCredential(cfg["ApiKey"]!), options);
#pragma warning restore OPENAI001
        var price = cfg.GetSection($"Prices:{deployment}").Get<Price>();
        return new MeteredChatClient(chat.AsIChatClient(), role, deployment, price, () => store.Project.LocalOnly);
    }
}

/// USD per 1M tokens, from Foundry:Prices:{deployment} in appsettings.json.
public record Price(decimal Input, decimal CachedInput, decimal Output);

/// Wraps every agent's client: after each call, records tokens, time and estimated cost into Meter.Calls.
/// The orchestrator points Meter.Calls at the reply being built, so each reply knows what it cost.
/// Also the one gate every model call passes: a local-only project never reaches Foundry, whatever button started the call.
public class MeteredChatClient(IChatClient inner, string role, string deployment, Price? price, Func<bool> localOnly) : DelegatingChatClient(inner)
{
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken ct = default)
    {
        if (localOnly()) throw new InvalidOperationException(Llm.LocalOnlyMessage);
        return base.GetStreamingResponseAsync(messages, options, ct);
    }

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken ct = default)
    {
        if (localOnly()) throw new InvalidOperationException(Llm.LocalOnlyMessage);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await base.GetResponseAsync(messages, options, ct);
        var u = response.Usage;
        var call = new ApiCall
        {
            Agent = role,
            Deployment = deployment,
            InputTokens = u?.InputTokenCount ?? 0,
            CachedInputTokens = u?.CachedInputTokenCount ?? 0,
            OutputTokens = u?.OutputTokenCount ?? 0,
            ReasoningTokens = u?.ReasoningTokenCount ?? 0,
            Seconds = Math.Round(sw.Elapsed.TotalSeconds, 1),
        };
        if (price != null)
            call.Cost = ((call.InputTokens - call.CachedInputTokens) * price.Input
                         + call.CachedInputTokens * price.CachedInput
                         + call.OutputTokens * price.Output) / 1_000_000m;
        Meter.Calls?.Add(call);
        return response;
    }
}

public static class Meter
{
    static readonly AsyncLocal<List<ApiCall>?> current = new();
    /// Where calls in this async flow are recorded (null = nowhere).
    public static List<ApiCall>? Calls { get => current.Value; set => current.Value = value; }
}

/// What every agent sees: the current model, constraints and the recent conversation.
static class Context
{
    public static string Build(Project p, string? about)
    {
        var sb = new StringBuilder();
        sb.AppendLine("CURRENT MODEL (JSON):").AppendLine(Json.Write(p.Model)).AppendLine();
        sb.AppendLine("CONSTRAINTS (user-confirmed, must be respected):");
        foreach (var c in p.Constraints.Where(c => c.Status == "active"))
            sb.AppendLine($"- {c.Id} [{c.Kind}] {c.Text}" + (c.ComponentId != null ? $" (locked component: {c.ComponentId})" : "")
                          + (c.MatchTech != null ? $" (match tech: {c.MatchTech})" : ""));
        sb.AppendLine().AppendLine("RECENT CONVERSATION:");
        foreach (var m in p.Messages.TakeLast(9).SkipLast(1))
            sb.AppendLine(m.Role == "user" ? $"user: {m.Text}" : $"assistant: {string.Join("; ", m.Bullets)}");
        if (about != null) sb.AppendLine().AppendLine($"The user selected component '{about}' on the diagram; the request is about it.");
        return sb.ToString();
    }
}

/// Cheap first hop: does this message change the design, or is it only a question?
public class RouterAgent(Llm llm, ILogger<RouterAgent> log)
{
    const string Instructions = """
        Classify the user's latest message about a software architecture diagram.
        question = they want something on the diagram explained, a review, or an estimate (capacity, sizing, cost, limits, "how many users can it hold?"); nothing should change.
        advise = they want to choose between design alternatives ("Redis or Cosmos for X?", "what are my options for Y?"). Not for estimates or explanations.
        flow = they want a step-by-step flow drawn or animated on the diagram ("animate how a message travels", "build a flow for login").
          Asking only to explain how something works is question, not flow.
        change = they want the design created, modified, simplified, scaled, or they accept a proposal ("yes, do it", "use option B").
        Reply with exactly one word: question, advise, flow or change.
        """;

    public async Task<string> RouteAsync(Project p, string request, CancellationToken ct)
    {
        if (p.Model.Connections.Count == 0) return "change";   // nothing designed yet (maybe only locked existing blocks)
        var recent = string.Join("\n", p.Messages.TakeLast(5).SkipLast(2)
            .Select(m => m.Role == "user" ? $"user: {m.Text}" : $"assistant: {string.Join("; ", m.Bullets)}"));
        List<ChatMessage> messages = [new(ChatRole.System, Instructions), new(ChatRole.User, $"RECENT:\n{recent}\n\nLATEST MESSAGE:\n{request}")];
        // plain text, not structured output: the mini model sometimes echoes a JSON schema back instead of filling it
        var response = await llm.For("Router").GetResponseAsync(messages, cancellationToken: ct);
        log.LogInformation("Router said: {Text}", response.Text);
        var word = response.Text.Trim().ToLowerInvariant();
        return word.StartsWith("question") ? "question" : word.StartsWith("advise") ? "advise" : word.StartsWith("flow") ? "flow" : "change";
    }
}

/// Turns an explanation into an ordered flow over the diagram's components. Never adds components;
/// C# maps each step to an existing link and draws a new link only when two components have none.
public class FlowAgent(Llm llm, ILogger<FlowAgent> log)
{
    const string Instructions = """
        Turn the explanation below into an animated flow on this architecture diagram.
        - Each step moves data or a call from one component to another: from and to are component ids from the model, never new ones.
        - A step that is work inside one component (validate a token, build a response, check a cache entry) uses the same id for from and to.
          Use this only when the explanation stresses that work; most steps move something between two components.
        - Prefer pairs that already have a connection (either direction). Only use a pair without one when the explanation needs it.
        - If the explanation mentions something the diagram doesn't have as its own component (e.g. a second instance),
          use the closest component and say it in the note (e.g. "instance B").
        - note: what moves and why, at most 20 words; include the payload or key when the explanation gives it.
        - label: 1-3 words, only needed for a pair with no connection.
        - 3-10 steps, in time order, following the explanation faithfully. name: at most 4 words.
        """;

    public async Task<FlowDraft> DraftAsync(Project p, string explanation, List<string> errors, CancellationToken ct)
    {
        List<ChatMessage> messages = [new(ChatRole.System, Instructions), new(ChatRole.User, Context.Build(p, null) + "\nEXPLANATION TO TURN INTO A FLOW:\n" + explanation)];
        if (errors.Count > 0) messages.Add(new(ChatRole.User, "Fix these problems and return the whole flow again:\n- " + string.Join("\n- ", errors)
            + "\nReply with JSON exactly in this shape: " + Shape));
        var response = await llm.For("Flow").GetResponseAsync<FlowDraft>(messages, cancellationToken: ct);
        if (response.TryGetResult(out var r) && r?.Steps.Count > 0) return r;
        // the mini model sometimes nests a good answer: in a schema shell ({"type":"object","properties":{…}}),
        // under another key ({"flow":{…}}), or as a bare list of steps. Take the first list of {from, to} objects anywhere.
        if (Salvage(response.Text) is { Steps.Count: > 0 } salvaged) return salvaged;
        log.LogWarning("Flow agent returned no steps: {Text}", response.Text);
        return new() { Raw = response.Text };
    }

    const string Shape = """{"name":"Message path","steps":[{"from":"component-id","to":"component-id","note":"what moves and why","label":null}]}""";

    static FlowDraft? Salvage(string text)
    {
        try
        {
            var start = text.IndexOfAny(['{', '[']);
            if (start < 0) return null;
            using var doc = System.Text.Json.JsonDocument.Parse(text[start..].TrimEnd('`', ' ', '\n', '\r'));
            string? name = null;
            List<FlowDraftStep>? steps = null;
            void Walk(System.Text.Json.JsonElement e)
            {
                if (steps != null) return;
                if (e.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    var items = e.EnumerateArray().ToList();
                    if (items.Count > 0 && items.All(i => i.ValueKind == System.Text.Json.JsonValueKind.Object && Has(i, "from") && Has(i, "to")))
                    { steps = System.Text.Json.JsonSerializer.Deserialize<List<FlowDraftStep>>(e.GetRawText(), Json.Options); return; }
                    foreach (var i in items) Walk(i);
                }
                else if (e.ValueKind == System.Text.Json.JsonValueKind.Object)
                    foreach (var prop in e.EnumerateObject())
                    {
                        if (name == null && prop.Name.Equals("name", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                            name = prop.Value.GetString();
                        Walk(prop.Value);
                    }
            }
            static bool Has(System.Text.Json.JsonElement o, string key) =>
                o.EnumerateObject().Any(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            Walk(doc.RootElement);
            return steps is { Count: > 0 } ? new FlowDraft { Name = name ?? "Flow", Steps = steps } : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }
}

/// Compares options for a design choice (gpt-5: needs judgement). Has no patch ability, so it can't change the diagram.
public class AdvisorAgent(Llm llm)
{
    const string Instructions = """
        You are a pragmatic software architect advising on a design choice for the architecture below. Do not change anything.
        - Give 2-3 realistic options, including one that reuses existing components when sensible.
        - Pros and cons: at most 3 each, at most 10 words each. Judge against the active constraints and NFRs.
        - fit: how the option sits with the constraints (e.g. "reuses locked Oracle; no new infra"), or null.
        - request: a one-sentence change request that would apply the option to this diagram.
        - recommendation: pick one and say why in at most 20 words.
        - focus: existing component ids the choice affects.
        """;

    public async Task<AdviceResponse> AdviseAsync(Project p, string request, string? about, CancellationToken ct)
    {
        List<ChatMessage> messages = [new(ChatRole.System, Instructions), new(ChatRole.User, Context.Build(p, about) + "\nQUESTION:\n" + request)];
        var response = await llm.For("Advisor").GetResponseAsync<AdviceResponse>(messages, cancellationToken: ct);
        return response.TryGetResult(out var r) && r != null ? r : new();
    }
}

public class ArchitectAgent(Llm llm)
{
    const string Instructions = """
        You are a pragmatic software architect. You edit an architecture model by returning patch operations; never redraw from scratch.

        Vocabulary:
        - component.type: client|frontend|service|gateway|function|database|cache|storage|queue|external
        - connection.kind: sync|async|stream
        - boundary.kind: container|network|region|trust-zone|team (deployment units, on-prem vs cloud, VNets, trust zones)
        - complexity: simple|balanced|scalable

        Ops (fields):
        - addComponent(component, constraintId?) / updateComponent(id, component = only fields to change, constraintId?) / removeComponent(id)
        - mergeComponents(ids, component = the merged one)
        - connect(connection{from,to,kind,protocol?,label?}) / disconnect(id) / updateConnection(id, connection = fields to change)
        - addBoundary(boundary{id,name,kind,parent?}) / removeBoundary(id) / moveToBoundary(ids, value = boundary id or "")
        - setComplexity(value) / setName(value)
        Patches are applied in order, so add components and boundaries before connections that use them.
        Flows are not yours: a separate Flow agent builds them, so never send setFlow or removeFlow.

        Rules:
        - Ids are short, stable kebab-case (order-svc). Reuse existing ids; never rename an id.
        - Make the smallest change set that satisfies the request. Prefer updateComponent over remove + add.
        - Respect active constraints. Components locked by an 'existing' constraint may be connected to, but never removed, merged or have their tech changed.
        - If an 'existing' constraint has no locked component yet, add a component for it and set constraintId to that constraint's id.
        - Prefer concrete technologies (e.g. Azure Service Bus) unless the user wants generic names.
        - Keep it readable: at most ~15 components unless asked for more.
        - Keep text on the diagram short: component name <= 3 words, tech <= 3 words, connection label and protocol <= 3 words each
          (e.g. label "OrderPlaced", protocol "REST"; never port numbers or sentences).
        - simple = fewest moving parts, accept lower scale; scalable = queues, caches, replicas, partitioning.
        - tradeoffs: at most 3, each at most 15 words.
        - If the model is empty or has no connections yet, build the first version: components, boundaries and connections.
          Components already there are existing systems: keep and connect them, don't add duplicates of them.
        - If the model name is "Untitled", also setName to a short system name.
        - If the user only asks a question or wants an explanation, return intent "question" with no patches.
        - suggestedConstraints: only hard facts the user stated that are not constraints yet. kind "existing" for systems that already exist
          (set componentId to the component that represents it), "must-use"/"must-not" with matchTech for mandated or banned technology,
          "nfr" for qualities such as load, latency, cost.
        """;

    public async Task<ArchitectResponse> ProposeAsync(Project p, string request, string? about, List<string> errors, CancellationToken ct)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, Instructions),
            new(ChatRole.User, Context.Build(p, about) + "\nREQUEST:\n" + request),
        ];
        if (errors.Count > 0)
            messages.Add(new(ChatRole.User, "Your previous patches were rejected. Fix these problems and return the full corrected patch list:\n- "
                                             + string.Join("\n- ", errors)));
        var response = await llm.For("Architect").GetResponseAsync<ArchitectResponse>(messages, cancellationToken: ct);
        return response.Result;
    }
}

public class ExplainerAgent(Llm llm)
{
    const string Instructions = """
        You explain a software architecture briefly to a visual thinker. A diagram is drawn from the component ids you put in "focus",
        so choose them carefully; the diagram does the explaining, your words only annotate it.
        - focus: 2-6 existing component ids most relevant to the question or change.
        - bullets: at most 5, each at most 15 words. No paragraphs, no preamble.
        - flowId: set it when the question is about how something works end to end and a matching, non-stale flow exists.
        - detail: null unless the user explicitly asks for detail or an in-depth explanation; then at most 120 words.
        - For a change: say what changed and why, focusing on the changed components.
          Do not repeat the trade-offs; they are shown to the user separately.
        """;

    public async Task<ExplainerResponse> ExplainAsync(Project p, string request, string? about, Revision? change, CancellationToken ct)
    {
        var what = change == null
            ? "USER QUESTION:\n" + request
            : $"""
               A CHANGE WAS JUST APPLIED for the request: {request}
               added: {string.Join(", ", change.Diff.Added)}; removed: {string.Join(", ", change.Diff.Removed)}; changed: {string.Join(", ", change.Diff.Changed)}
               trade-offs: {string.Join(" | ", change.Tradeoffs)}
               Explain the change.
               """;
        List<ChatMessage> messages = [new(ChatRole.System, Instructions), new(ChatRole.User, Context.Build(p, about) + "\n" + what)];
        // one retry: the mini model occasionally echoes the JSON schema instead of filling it (parses to no bullets)
        ExplainerResponse result = new();
        for (var i = 0; i < 2 && result.Bullets.Count == 0; i++)
        {
            var response = await llm.For("Explainer").GetResponseAsync<ExplainerResponse>(messages, cancellationToken: ct);
            result = response.TryGetResult(out var r) && r != null ? r : new();
        }
        return result;
    }

    /// One or two sentences for the Projects list: what the system does and its main pieces.
    public async Task<string> DescribeAsync(Project p, CancellationToken ct)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, "Describe this software system for a project list in at most 2 short sentences (25 words total): "
                                 + "what it does and its main technologies. Plain text, no preamble, no markdown."),
            new(ChatRole.User, Json.Write(p.Model)),
        ];
        var response = await llm.For("Explainer").GetResponseAsync(messages, cancellationToken: ct);
        return response.Text.Trim();
    }
}
