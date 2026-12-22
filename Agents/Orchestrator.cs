using System.Text.Json;
using Blocks.Model;

namespace Blocks.Agents;

/// Every project (chat + all revisions + constraints) is one readable JSON file: App_Data/projects/{id}.json.
/// Nothing is ever deleted; "New" just starts another file. The open project is kept in memory.
public class ProjectStore
{
    readonly string dir;
    static readonly JsonSerializerOptions Pretty = new(Json.Options) { WriteIndented = true };
    public Project Project { get; private set; }

    public record Info(string Id, string Title, string? Description, DateTime Updated, int Calls, long Tokens, decimal Cost, bool LocalOnly);

    public ProjectStore(IWebHostEnvironment env)
    {
        var appData = Path.Combine(env.ContentRootPath, "App_Data");
        dir = Path.Combine(appData, "projects");
        Directory.CreateDirectory(dir);

        // one-time move of the old single-project file
        var legacy = Path.Combine(appData, "project.json");
        if (File.Exists(legacy))
        {
            var old = Read(legacy) ?? new();
            old.Id = NewId(File.GetLastWriteTime(legacy));
            File.WriteAllText(FileOf(old.Id), JsonSerializer.Serialize(old, Pretty));
            File.Move(legacy, legacy + ".migrated", overwrite: true);
        }

        Project = List().FirstOrDefault() is { } latest ? Load(latest.Id) : Create();
    }

    /// Newest first.
    public List<Info> List() => Directory.GetFiles(dir, "*.json")
        .Select(f => (file: f, p: Read(f)))
        .Where(x => x.p != null)
        .Select(x => new Info(x.p!.Id, x.p.Title, x.p.Description, File.GetLastWriteTime(x.file),
                              x.p.Calls.Count(), x.p.Calls.Sum(c => c.InputTokens + c.OutputTokens), x.p.Cost, x.p.LocalOnly))
        .OrderByDescending(i => i.Updated).ToList();

    public void Open(string id) => Project = Load(id);

    /// The open project, or that project loaded from its file.
    public Project Get(string id) => id == Project.Id ? Project : Load(id);

    public void Rename(string id, string? name, string? description)
    {
        var p = Get(id);
        p.Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        p.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Save(p);
    }

    /// Not erased: the file moves to App_Data/projects/deleted/, so it can be put back by hand.
    public void Delete(string id)
    {
        var deleted = Path.Combine(dir, "deleted");
        Directory.CreateDirectory(deleted);
        File.Move(FileOf(id), Path.Combine(deleted, $"{Path.GetFileName(id)}.json"), overwrite: true);
        if (id == Project.Id) Project = List().FirstOrDefault() is { } next ? Load(next.Id) : Create();
    }

    public Project Create()
    {
        Project = new Project { Id = NewId(DateTime.Now) };
        Save();
        return Project;
    }

    /// A new project from an import file: each revision is checked like an agent's change, then added in order. Opens it.
    public Project Import(ProjectImport data)
    {
        var constraints = NormalizeConstraints(data.Constraints);
        var before = new ArchitectureModel();
        for (var i = 0; i < data.Revisions.Count; i++)
        {
            var check = Validator.Validate(before, data.Revisions[i].Model, constraints);
            if (!check.Ok) throw new FormatException($"Revision {i + 1} ({data.Revisions[i].Trigger}) isn't valid: {string.Join(" ", check.Errors)}");
            before = data.Revisions[i].Model;
        }

        var p = new Project
        {
            Id = NewId(DateTime.Now),
            Name = string.IsNullOrWhiteSpace(data.Title) ? null : data.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(data.Description) ? null : data.Description.Trim(),
            Constraints = constraints,
            LocalOnly = data.LocalOnly == true,
        };
        Project = p;
        foreach (var r in data.Revisions) AddRevision(r.Model, r.Trigger, tradeoffs: r.Tradeoffs);
        var n = 0;
        foreach (var d in data.DeepDives)
        {
            d.Id = $"d{++n}";
            d.CreatedAt = DateTime.Now;
            d.StartRevisionId = p.CurrentRevisionId;
            d.VariantId = null;
            if (string.IsNullOrWhiteSpace(d.Title)) d.Title = $"Deep dive {n}";
            foreach (var e in d.Messages) { e.Calls = []; e.RevisionId = null; }
            p.DeepDives.Add(d);
        }
        Save();
        return p;
    }

    /// Updates the open project (and its open tab) from a file: the file's last revision becomes one new revision
    /// (none if the diagram is unchanged), its constraints replace the tab's when it has any, its description replaces ours,
    /// and deep dives match by title: new notes and Q&A are added, your own entries stay. Returns what changed.
    public string ImportInto(ProjectImport data)
    {
        var p = Project;
        var last = data.Revisions[^1];
        var constraints = data.Constraints.Count == 0 ? p.Constraints : NormalizeConstraints(data.Constraints);
        var check = Validator.Validate(p.Model, last.Model, constraints);
        if (!check.Ok) throw new FormatException($"The file's diagram ({last.Trigger}) isn't valid here: {string.Join(" ", check.Errors)}");

        var changes = new List<string>();
        if (p.Current == null || Json.Write(last.Model) != Json.Write(p.Model))
        {
            var rev = AddRevision(last.Model, $"Imported: {last.Trigger}", tradeoffs: last.Tradeoffs);
            changes.Add($"diagram → {rev.Id}");
        }
        else changes.Add("diagram unchanged");
        if (data.Constraints.Count > 0 && Json.Write(constraints) != Json.Write(p.Constraints)) { p.Constraints = constraints; changes.Add($"{constraints.Count} constraints"); }
        if (!string.IsNullOrWhiteSpace(data.Description) && data.Description.Trim() != p.Description) { p.Description = data.Description.Trim(); changes.Add("description"); }
        if (p.Name == null && !string.IsNullOrWhiteSpace(data.Title)) p.Name = data.Title.Trim();
        if (data.LocalOnly == true && !p.LocalOnly) { p.LocalOnly = true; changes.Add("now local-only"); }

        int added = 0, created = 0;
        foreach (var d in data.DeepDives)
        {
            foreach (var e in d.Messages) { e.Calls = []; e.RevisionId = null; }
            var mine = p.DeepDives.FirstOrDefault(x => x.Title.Equals(d.Title.Trim(), StringComparison.OrdinalIgnoreCase));
            if (mine != null)
            {
                var have = mine.Messages.Select(e => (e.Role, e.Text.Trim())).ToHashSet();
                foreach (var e in d.Messages.Where(e => !have.Contains((e.Role, e.Text.Trim())))) { mine.Messages.Add(e); added++; }
                continue;
            }
            d.Id = $"d{p.DeepDives.Select(x => int.TryParse(x.Id.TrimStart('d'), out var n) ? n : 0).DefaultIfEmpty().Max() + 1}";
            d.CreatedAt = DateTime.Now;
            d.StartRevisionId = p.CurrentRevisionId;
            d.VariantId = p.Variants.Count == 0 ? null : p.ActiveVariantId;
            if (string.IsNullOrWhiteSpace(d.Title)) d.Title = $"Deep dive {d.Id}";
            p.DeepDives.Add(d);
            created++;
        }
        if (created > 0) changes.Add($"{created} new deep dive(s)");
        if (added > 0) changes.Add($"{added} new note(s)/answer(s) in existing dives");
        Save();
        return string.Join(", ", changes);
    }

    static List<Constraint> NormalizeConstraints(List<Constraint> list) => list.Select((c, i) => new Constraint
    {
        Id = string.IsNullOrWhiteSpace(c.Id) ? $"k{i + 1}" : c.Id, Kind = Vocab.ConstraintKinds.Contains(c.Kind) ? c.Kind : "nfr",
        Text = c.Text, ComponentId = c.ComponentId, MatchTech = c.MatchTech, Status = "active",
    }).ToList();

    public void SetLocalOnly(string id, bool on)
    {
        var p = Get(id);
        p.LocalOnly = on;
        Save(p);
    }

    public string? ModelJson(string id) =>
        File.Exists(FileOf(id)) ? JsonSerializer.Serialize(Load(id).Model, Pretty) : null;

    /// The project as a study note, or null if there is no such project. Reads the open project when it is the one asked for.
    public (string FileName, string Text)? Markdown(string id)
    {
        if (id != Project.Id && !File.Exists(FileOf(id))) return null;
        var p = Get(id);
        return (MarkdownExport.FileName(p), MarkdownExport.Write(p));
    }

    public void Save() => Save(Project);
    public void Save(Project p) => File.WriteAllText(FileOf(p.Id), JsonSerializer.Serialize(p, Pretty));

    Project Load(string id) => Read(FileOf(id)) ?? throw new FileNotFoundException($"No project '{id}'");
    static Project? Read(string file) => JsonSerializer.Deserialize<Project>(File.ReadAllText(file), Json.Options);
    string FileOf(string id) => Path.Combine(dir, Path.GetFileName(id) + ".json");   // GetFileName: no path tricks
    string NewId(DateTime at)
    {
        var id = at.ToString("yyyyMMdd-HHmmss");
        for (var n = 2; File.Exists(FileOf(id)); n++) id = $"{at:yyyyMMdd-HHmmss}-{n}";
        return id;
    }

    public Revision AddRevision(ArchitectureModel model, string trigger, List<PatchOp>? patches = null, List<string>? tradeoffs = null)
    {
        var rev = new Revision
        {
            Id = $"r{Project.Revisions.Count + 1}",
            ParentId = Project.CurrentRevisionId,
            Trigger = trigger,
            Model = model,
            Patches = patches ?? [],
            Diff = PatchApplier.ComputeDiff(Project.Model, model),
            Tradeoffs = tradeoffs ?? [],
        };
        rev.Variant = Project.Variants.Count == 0 || Project.IsActive(null) ? null : Project.ActiveVariantId;
        Project.Revisions.Add(rev);
        Project.CurrentRevisionId = rev.Id;
        return rev;
    }

    public void View(string revisionId) { Project.CurrentRevisionId = revisionId; Save(); }

    /// New diagram tab from the revision on screen: copies the constraints, starts an empty chat, and opens it.
    public Variant Fork(string name)
    {
        var p = Project;
        if (p.Variants.Count == 0)
        {
            p.Variants.Add(new Variant { Id = Variant.Original, Name = "Original", CreatedAt = p.CreatedAt });
            p.ActiveVariantId = Variant.Original;
        }
        var n = p.Variants.Count + 1;
        while (p.Variants.Any(v => v.Id == $"v{n}")) n++;
        var fork = new Variant
        {
            Id = $"v{n}",
            Name = string.IsNullOrWhiteSpace(name) ? $"Variant {n}" : name.Trim(),
            ForkedFrom = p.CurrentRevisionId,
            CurrentRevisionId = p.CurrentRevisionId,
            Constraints = Json.Clone(p.Constraints),
        };
        p.Variants.Add(fork);
        SwitchVariant(fork.Id);   // saves
        return fork;
    }

    /// Put the open tab's chat/constraints/head away and bring out another tab's.
    public void SwitchVariant(string id)
    {
        var p = Project;
        if (p.IsActive(id) || p.VariantOf(id) is not { } to || p.ActiveVariant is not { } from) return;
        (from.Messages, from.Constraints, from.CurrentRevisionId) = (p.Messages, p.Constraints, p.CurrentRevisionId);
        (p.Messages, p.Constraints, p.CurrentRevisionId) = (to.Messages, to.Constraints, to.CurrentRevisionId);
        (to.Messages, to.Constraints, to.CurrentRevisionId) = ([], [], null);   // the open tab's live in the project
        p.ActiveVariantId = to.Id;
        Save();
    }

    public void SetTabOrder(List<string> keys) { Project.TabOrder = keys; Save(); }

    public void RenameVariant(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Project.VariantOf(id) is not { } v) return;
        v.Name = name.Trim();
        Save();
    }

    /// Remove a tab (not the last one). Its chat's cost stays in the project total; its revisions stay in the file, unlisted.
    public void DeleteVariant(string id)
    {
        var p = Project;
        if (p.Variants.Count < 2 || p.VariantOf(id) is not { } v) return;
        if (p.IsActive(id)) SwitchVariant(p.Variants.First(x => x != v).Id);
        p.OtherCalls.AddRange(v.Messages.SelectMany(m => m.Calls));
        p.Variants.Remove(v);
        Save();
    }

    /// Delete a flow as a new revision (no model call), so the previous revision still has it.
    public void RemoveFlow(string flowId)
    {
        var name = Project.Model.Flows.FirstOrDefault(f => f.Id == flowId)?.Name ?? flowId;
        List<PatchOp> patches = [new() { Op = "removeFlow", Id = flowId }];
        var applied = PatchApplier.Apply(Project.Model, patches);
        if (applied.Errors.Count > 0) return;
        AddRevision(applied.Model, $"Removed flow: {name}", patches);
        Save();
    }

    /// Rename a flow as a new revision (no model call): a fork sharing the old revision keeps the old name. The id stays.
    public void RenameFlow(string flowId, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || Project.Model.Flows.FirstOrDefault(f => f.Id == flowId) is not { } flow || flow.Name == name) return;
        var renamed = Json.Clone(flow);
        renamed.Name = name;
        List<PatchOp> patches = [new() { Op = "setFlow", Flow = renamed }];
        var applied = PatchApplier.Apply(Project.Model, patches);
        if (applied.Errors.Count > 0) return;
        AddRevision(applied.Model, $"Renamed flow: {flow.Name} → {name}", patches);
        Save();
    }

    /// Hand-edited steps (where, direction, note, order) as one new revision. Clears ⚠ stale once every step is valid.
    public void SaveFlowSteps(string flowId, List<FlowStep> steps)
    {
        if (Project.Model.Flows.FirstOrDefault(f => f.Id == flowId) is not { } flow) return;
        var m = Project.Model;
        steps = steps.Where(s => s.Node != null ? m.Components.Any(c => c.Id == s.Node) : m.Connections.Any(c => c.Id == s.Conn))
                     .Select(s => new FlowStep { Conn = s.Node == null ? s.Conn : null, Node = s.Node, Reverse = s.Node == null && s.Reverse, Note = s.Note?.Trim() })
                     .ToList();
        if (steps.Count == 0 || Json.Write(steps) == Json.Write(flow.Steps)) return;
        var edited = Json.Clone(flow);
        edited.Steps = steps;
        edited.Stale = false;
        List<PatchOp> patches = [new() { Op = "setFlow", Flow = edited }];
        var applied = PatchApplier.Apply(Project.Model, patches);
        if (applied.Errors.Count > 0) return;
        AddRevision(applied.Model, $"Edited flow steps: {flow.Name}", patches);
        Save();
    }

    public void AddConstraint(Constraint c)
    {
        c.Id = $"k{Project.Constraints.Select(x => int.TryParse(x.Id.TrimStart('k'), out var n) ? n : 0).DefaultIfEmpty().Max() + 1}";
        Project.Constraints.Add(c);
        Save();
    }

    /// "Already exists" picked from the catalog: add the component in code (a revision, no model call) and lock it.
    /// If the diagram already has it (Catalog.Match), just lock that component.
    public void AddExisting(Constraint c, Catalog.Item item)
    {
        if (Catalog.Match(Project.Model, item) is { } present) c.ComponentId = present.Id;
        else
        {
            List<PatchOp> patches = [new() { Op = "addComponent", Component = new Component { Id = item.Id, Name = item.Name, Type = item.Type, Tech = item.Tech } }];
            var applied = PatchApplier.Apply(Project.Model, patches);
            if (applied.Errors.Count > 0) throw new InvalidOperationException(string.Join("; ", applied.Errors));
            AddRevision(applied.Model, $"Existing: {item.Name}", patches);
            c.ComponentId = item.Id;
        }
        AddConstraint(c);   // saves
    }

    public void RemoveConstraint(string id) { Project.Constraints.RemoveAll(c => c.Id == id); Save(); }

    public void AcceptConstraint(string id)
    {
        if (Project.Constraints.FirstOrDefault(c => c.Id == id) is { } c) { c.Status = "active"; Save(); }
    }
}

/// One chat turn: Router (question, advise or change?) -> Architect proposes patches -> code applies + validates (retry)
/// -> new revision -> Explainer annotates. Questions skip straight to the Explainer; advise goes to the Advisor only.
public class Orchestrator(ProjectStore store, RouterAgent router, ArchitectAgent architect, ExplainerAgent explainer, AdvisorAgent advisor,
                          FlowAgent flowAgent, ILogger<Orchestrator> log)
{
    const int MaxRetries = 2;
    Action<string> status = _ => { };

    /// <param name="intent">Skip the Router when the caller already knows (e.g. "change" for an Advisor option's "Use this").</param>
    /// <param name="source">For "flow": the explanation to turn into a flow (default: the latest explanation in the chat).</param>
    public async Task<ChatEntry> SendAsync(string text, string? about, Action<string>? progress = null, string? intent = null,
                                           string? source = null, CancellationToken ct = default)
    {
        status = progress ?? (_ => { });
        var p = store.Project;
        if (p.LocalOnly) return new ChatEntry { Role = "assistant", Errors = [Llm.LocalOnlyMessage] };   // not even the message is kept
        p.Messages.Add(new ChatEntry { Role = "user", Text = text, About = about });
        var reply = new ChatEntry { Role = "assistant" };
        p.Messages.Add(reply);
        Meter.Calls = reply.Calls;   // every model call below is recorded on this reply
        try
        {
            status("Reading your message…");
            var routed = intent ?? await Timed("Router", () => router.RouteAsync(p, text, ct));
            reply.Route = routed;
            reply.RouteChosen = intent != null;
            if (routed == "flow")
                await FlowAsync(p, text, source, reply, ct);
            else
                await RunAsync(p, text, about, reply, routed, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Turn failed");
            reply.Errors.Add(ex.Message);
        }
        Meter.Calls = null;
        log.LogInformation("Turn cost ${Cost:0.0000} over {Count} call(s); project total ${Total:0.0000}", reply.Cost, reply.Calls.Count, p.Cost);
        store.Save();
        return reply;
    }

    async Task RunAsync(Project p, string text, string? about, ChatEntry reply, string intent, CancellationToken ct)
    {
        var before = p.Model;
        var errors = new List<string>();
        ArchitectResponse proposal = new();
        PatchApplier.Result? applied = null;
        List<Constraint> constraints = p.Constraints;
        List<string> warnings = [];

        log.LogInformation("Intent={Intent}", intent);

        if (intent == "advise")
        {
            status("Advisor is comparing options…");
            var advice = await Timed("Advisor", () => advisor.AdviseAsync(p, text, about, ct));
            var known = p.Model.Components.Select(c => c.Id!).ToHashSet();
            reply.Options = advice.Options.Take(3).ToList();
            reply.Recommendation = advice.Recommendation;
            reply.Focus = advice.Focus.Where(known.Contains).ToList();
            if (reply.Options.Count == 0) reply.Errors.Add("The Advisor returned no options; try rephrasing.");
            if (reply.Focus.Count > 0)
                reply.Diagram = MermaidRenderer.Render(p.Model, new RenderOptions { OnlyFocus = true, Focus = reply.Focus.ToHashSet(), Locked = p.LockedIds() });
            return;
        }

        for (var attempt = 0; intent == "change" && attempt <= MaxRetries; attempt++)
        {
            status(attempt == 0 ? "Architect is designing…" : $"Architect is fixing {errors.Count} problem(s), retry {attempt}…");
            proposal = await Timed($"Architect attempt {attempt + 1}", () => architect.ProposeAsync(p, text, about, errors, ct));
            proposal.Patches.RemoveAll(x => x.Op is "setFlow" or "removeFlow");   // flows belong to the Flow agent
            log.LogInformation("Architect intent={Intent} patches={Count}", proposal.Intent, proposal.Patches.Count);
            if (proposal.Intent == "question" || proposal.Patches.Count == 0) { applied = null; errors = []; break; }

            applied = PatchApplier.Apply(before, proposal.Patches);
            constraints = Json.Clone(p.Constraints);
            foreach (var (constraintId, componentId) in applied.Bindings)
                if (constraints.FirstOrDefault(c => c.Id == constraintId && c.Kind == "existing") is { } k) k.ComponentId = componentId;

            var check = Validator.Validate(before, applied.Model, constraints);
            errors = [.. applied.Errors, .. check.Errors];
            warnings = check.Warnings;
            if (errors.Count == 0) break;
            log.LogWarning("Rejected patches: {Errors}", string.Join(" | ", errors));
        }

        if (errors.Count > 0)
        {
            reply.Text = $"I couldn't produce a valid change after {MaxRetries + 1} tries:";
            reply.Errors = errors;
            return;
        }

        Revision? rev = null;
        if (applied != null)
        {
            // a flow whose links were removed or now point elsewhere tells an old story: flag it (rebuild or delete in the Flows panel)
            var oldEnds = before.Connections.ToDictionary(c => c.Id!, c => (c.From, c.To));
            var newEnds = applied.Model.Connections.ToDictionary(c => c.Id!, c => (c.From, c.To));
            foreach (var f in applied.Model.Flows.Where(f => f.Steps.Any(s => s.Conn != null && (!oldEnds.TryGetValue(s.Conn, out var o)
                                                                             || !newEnds.TryGetValue(s.Conn, out var n) || o != n))))
                f.Stale = true;
            p.Constraints = constraints;
            rev = store.AddRevision(applied.Model, text, proposal.Patches, proposal.Tradeoffs);
            reply.RevisionId = rev.Id;
            reply.Tradeoffs = proposal.Tradeoffs;
            reply.Errors = warnings;
        }
        var componentIds = p.Model.Components.Select(c => c.Id).ToHashSet();
        foreach (var s in proposal.SuggestedConstraints.Where(s => p.Constraints.All(c => !c.Text.Equals(s.Text, StringComparison.OrdinalIgnoreCase))))
        {
            var kind = Vocab.ConstraintKinds.Contains(s.Kind) ? s.Kind : "nfr";
            var n = p.Constraints.Count + 1;
            while (p.Constraints.Any(c => c.Id == $"s{n}")) n++;
            p.Constraints.Add(new Constraint
            {
                Id = $"s{n}", Kind = kind, Text = s.Text, Status = "pending",
                ComponentId = kind == "existing" && componentIds.Contains(s.ComponentId) ? s.ComponentId : null,
                MatchTech = kind is "must-use" or "must-not" ? s.MatchTech : null,
            });
        }

        status("Explainer is annotating…");
        var ex = await Timed("Explainer", () => explainer.ExplainAsync(p, text, about, rev, ct));
        var model = p.Model;
        var ids = model.Components.Select(c => c.Id!).ToHashSet();
        reply.Bullets = ex.Bullets.Take(5).ToList();
        reply.Detail = ex.Detail;
        reply.Focus = ex.Focus.Where(ids.Contains).ToList();
        if (reply.Focus.Count == 0 && rev != null) reply.Focus = [.. rev.Diff.Added, .. rev.Diff.Changed];

        if (rev != null && p.Description == null)
        {
            status("Describing the project…");
            p.Description = await Timed("Describe", () => explainer.DescribeAsync(p, ct));
        }

        var flow = model.Flows.FirstOrDefault(f => f.Id == ex.FlowId);
        reply.Diagram = MermaidRenderer.Render(model, new RenderOptions
        {
            OnlyFocus = true,
            Flow = flow,
            Focus = reply.Focus.ToHashSet(),
            Locked = p.LockedIds(),
            Diff = rev?.Diff,
        });
    }

    /// Flow agent drafts component-to-component steps; here each step becomes an existing link (same or reverse
    /// direction) or, if there is none, a new link. Saved as a revision, so it shows in history and can be undone.
    async Task FlowAsync(Project p, string text, string? source, ChatEntry reply, CancellationToken ct)
    {
        // a typed request ("animate how login works") is the subject; the latest chat answer only helps when the request points at it
        var explanation = source ?? (LatestExplanation(p) is { } latest
            ? $"{text}\n\n(Latest answer in the chat; use it only if the request above refers to it, e.g. \"this\", \"that answer\":\n{latest})"
            : text);
        var errors = new List<string>();
        string? lastRaw = null;   // the model's reply when no steps could be read: shown under "detail" if every try fails
        for (var attempt = 0; attempt <= 2; attempt++)   // mini calls are cheap (~$0.001)
        {
            status(attempt == 0 ? "Flow agent is mapping the steps…" : "Flow agent is fixing the steps…");
            var draft = await Timed("Flow", () => flowAgent.DraftAsync(p, explanation, errors, ct));
            var model = p.Model;
            var ids = model.Components.Select(c => c.Id!).ToHashSet();
            errors = draft.Steps.Where(s => !ids.Contains(s.From) || !ids.Contains(s.To))
                .Select(s => $"Step {s.From} -> {s.To}: both must be existing component ids.").ToList();
            if (draft.Steps.Count == 0)
            {
                lastRaw = draft.Raw;
                errors.Add(draft.Raw is { } raw && raw.Contains("\"properties\"") && raw.Contains("\"description\"")
                    ? "You sent back the JSON schema itself, not a flow. Fill it in: real component ids and notes for each step."
                    : "No steps returned.");
            }
            if (errors.Count > 0) continue;

            var patches = new List<PatchOp>();
            var added = new Dictionary<(string, string), string>();
            var next = model.Connections.Select(c => int.TryParse(c.Id?.TrimStart('c'), out var n) ? n : 0).DefaultIfEmpty().Max() + 1;
            var flow = new Flow { Id = PatchApplier.Kebab(draft.Name), Name = draft.Name };
            foreach (var s in draft.Steps)
            {
                if (s.From == s.To) { flow.Steps.Add(new FlowStep { Node = s.From, Note = s.Note }); continue; }
                var reverse = false;
                var conn = model.Connections.FirstOrDefault(c => c.From == s.From && c.To == s.To)?.Id
                           ?? added.GetValueOrDefault((s.From, s.To));
                if (conn == null && model.Connections.FirstOrDefault(c => c.From == s.To && c.To == s.From) is { } back) { conn = back.Id; reverse = true; }
                if (conn == null)
                {
                    conn = added[(s.From, s.To)] = $"c{next++}";
                    patches.Add(new PatchOp { Op = "connect", Connection = new Connection { Id = conn, From = s.From, To = s.To, Kind = "async", Label = s.Label ?? "flow" } });
                }
                flow.Steps.Add(new FlowStep { Conn = conn, Note = s.Note, Reverse = reverse });
            }
            patches.Add(new PatchOp { Op = "setFlow", Flow = flow });

            var applied = PatchApplier.Apply(model, patches);
            errors = [.. applied.Errors, .. Validator.Validate(model, applied.Model, p.Constraints).Errors];
            if (errors.Count > 0) continue;

            var rev = store.AddRevision(applied.Model, $"Flow: {flow.Name}", patches);
            reply.RevisionId = rev.Id;
            reply.FlowId = flow.Id;
            reply.Bullets = [$"{flow.Steps.Count} steps" + (added.Count > 0 ? $"; drew {added.Count} new link(s) the flow needed" : "; uses existing links only"),
                             "▶ Play it below, or read the steps under Flows in the sidebar."];
            reply.Diagram = MermaidRenderer.Render(applied.Model, new RenderOptions { OnlyFocus = true, Flow = flow, Locked = p.LockedIds() });
            return;
        }
        reply.Text = "I couldn't map that explanation onto the diagram:";
        reply.Errors = errors;
        if (lastRaw != null) reply.Detail = "What the Flow agent sent back:\n" + (lastRaw.Length > 2000 ? lastRaw[..2000] + "…" : lastRaw);
    }

    /// Question, bullets and detail of the most recent Explainer answer.
    static string? LatestExplanation(Project p)
    {
        var i = p.Messages.FindLastIndex(m => m.Role == "assistant" && m.Bullets.Count > 0 && m.RevisionId == null && m.Options.Count == 0);
        return i < 0 ? null : Explanation(p, i);
    }

    public static string ExplanationTitle(Project p, int replyIndex) =>
        replyIndex > 0 && p.Messages[replyIndex - 1].Text is { Length: > 0 } q ? (q.Length > 80 ? q[..80] + "…" : q) : "latest explanation";

    public static string Explanation(Project p, int replyIndex)
    {
        var r = p.Messages[replyIndex];
        var q = replyIndex > 0 ? p.Messages[replyIndex - 1].Text : "";
        var options = r.Options.Select(o => $"- Option {o.Name}: pros {string.Join("; ", o.Pros)}; cons {string.Join("; ", o.Cons)}");
        return $"Question: {q}\nAnswer:\n- {string.Join("\n- ", r.Bullets)}" + (r.Detail != null ? $"\n{r.Detail}" : "")
               + (r.Options.Count > 0 ? "\n" + string.Join("\n", options) : "")
               + (r.Recommendation != null ? $"\nRecommendation: {r.Recommendation}" : "");
    }

    /// (Re)write a project's description from its current diagram; the call is counted in that project's cost.
    public async Task<string?> DescribeAsync(string projectId, CancellationToken ct = default)
    {
        var p = store.Get(projectId);
        if (p.LocalOnly) throw new InvalidOperationException(Llm.LocalOnlyMessage);   // the gate in Llm only sees the open project
        if (p.Model.Components.Count == 0) return null;
        Meter.Calls = p.OtherCalls;
        try { p.Description = await explainer.DescribeAsync(p, ct); }
        finally { Meter.Calls = null; }
        store.Save(p);
        return p.Description;
    }

    async Task<T> Timed<T>(string what, Func<Task<T>> call)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = await call();
        log.LogInformation("{What} took {Seconds:0.0}s", what, sw.Elapsed.TotalSeconds);
        return result;
    }
}
