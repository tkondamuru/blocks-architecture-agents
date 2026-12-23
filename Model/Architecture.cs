using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blocks.Model;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Clone<T>(T value) => JsonSerializer.Deserialize<T>(Write(value), Options)!;
}

public static class Vocab
{
    public static readonly string[] ComponentTypes =
        ["client", "frontend", "service", "gateway", "function", "database", "cache", "storage", "queue", "external"];
    public static readonly string[] ConnectionKinds = ["sync", "async", "stream"];
    public static readonly string[] BoundaryKinds = ["container", "network", "region", "trust-zone", "team"];
    public static readonly string[] Complexity = ["simple", "balanced", "scalable"];
    public static readonly string[] ConstraintKinds = ["existing", "must-use", "must-not", "nfr"];
}

// ---------- The diagram's source of truth ----------

public class ArchitectureModel
{
    public string Name { get; set; } = "Untitled";
    public string Complexity { get; set; } = "balanced";
    public List<Component> Components { get; set; } = [];
    public List<Connection> Connections { get; set; } = [];
    public List<Boundary> Boundaries { get; set; } = [];
    public List<Flow> Flows { get; set; } = [];
}

public class Component
{
    [Description("Stable kebab-case id, e.g. order-svc")] public string? Id { get; set; }
    public string? Name { get; set; }
    [Description("client|frontend|service|gateway|function|database|cache|storage|queue|external")] public string? Type { get; set; }
    [Description("Concrete technology, e.g. Azure Service Bus")] public string? Tech { get; set; }
    [Description("Id of the boundary it sits in; empty string to clear")] public string? Boundary { get; set; }
    public string? Notes { get; set; }
}

public class Connection
{
    public string? Id { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
    [Description("sync|async|stream")] public string? Kind { get; set; }
    public string? Protocol { get; set; }
    public string? Label { get; set; }
}

public class Boundary
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    [Description("container|network|region|trust-zone|team")] public string? Kind { get; set; }
    [Description("Optional parent boundary id for nesting")] public string? Parent { get; set; }
}

public class Flow
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public List<FlowStep> Steps { get; set; } = [];
    public bool Stale { get; set; }                    // a later change removed some of its links: rebuild or delete it
}

public class FlowStep
{
    [Description("Connection id")] public string? Conn { get; set; }
    public string? Node { get; set; }                  // instead of Conn: work done inside one component (validate, transform, cache)
    public string? Note { get; set; }
    public bool Reverse { get; set; }                  // data moves against the link's arrow (e.g. a reply)
}

// ---------- Constraints (user-owned) ----------

public class Constraint
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "nfr";          // existing | must-use | must-not | nfr
    public string Text { get; set; } = "";
    public string? ComponentId { get; set; }           // existing: the locked component
    public string? MatchTech { get; set; }             // must-use / must-not: substring of a component's tech or name, or a connection's protocol
    public string Status { get; set; } = "active";     // active | pending (suggested by agent)
}

// ---------- Agent contracts ----------

public class PatchOp
{
    [Description("addComponent|updateComponent|removeComponent|mergeComponents|connect|disconnect|updateConnection|addBoundary|removeBoundary|moveToBoundary|setFlow|removeFlow|setComplexity|setName")]
    public string Op { get; set; } = "";
    [Description("Target id for update/remove/disconnect ops")] public string? Id { get; set; }
    [Description("Ids for mergeComponents / moveToBoundary")] public List<string>? Ids { get; set; }
    [Description("For add/update/merge: fields to set (only non-null fields are applied on update)")] public Component? Component { get; set; }
    public Connection? Connection { get; set; }
    public Boundary? Boundary { get; set; }
    public Flow? Flow { get; set; }
    [Description("moveToBoundary: boundary id. setComplexity: simple|balanced|scalable. setName: system name")] public string? Value { get; set; }
    [Description("Bind the added/updated component to this 'existing' constraint id (locks it)")] public string? ConstraintId { get; set; }
}

public class ArchitectResponse
{
    [Description("change = patches modify the design; question = user only asked something, no patches")]
    public string Intent { get; set; } = "change";
    public List<PatchOp> Patches { get; set; } = [];
    [Description("At most 3 trade-offs, each at most 15 words, e.g. 'No queue: simpler, but orders fail if inventory is down'")]
    public List<string> Tradeoffs { get; set; } = [];
    [Description("Hard facts the user stated that are not constraints yet")]
    public List<SuggestedConstraint> SuggestedConstraints { get; set; } = [];
}

public class SuggestedConstraint
{
    [Description("existing (a system that already exists) | must-use | must-not | nfr")] public string Kind { get; set; } = "nfr";
    [Description("Short, at most 10 words")] public string Text { get; set; } = "";
    [Description("existing: id of the component that represents it")] public string? ComponentId { get; set; }
    [Description("must-use / must-not: technology substring to match in a component's tech or name or a connection's protocol, e.g. Kubernetes, REST")] public string? MatchTech { get; set; }
}

public class ExplainerResponse
{
    [Description("Component ids this answer is about")] public List<string> Focus { get; set; } = [];
    [Description("At most 5 short bullets")] public List<string> Bullets { get; set; } = [];
    [Description("Optional flow id to show step by step")] public string? FlowId { get; set; }
    [Description("Only when the user asked for detail; otherwise null")] public string? Detail { get; set; }
}

/// Flow agent output: steps between components; C# maps each step to a connection (drawing a new one only if none exists).
public class FlowDraft
{
    [Description("Flow name, at most 4 words, e.g. 'Cross-instance message'")] public string Name { get; set; } = "";
    [Description("3-10 steps in order")] public List<FlowDraftStep> Steps { get; set; } = [];
    [JsonIgnore] public string? Raw { get; set; }     // the model's reply when no steps could be read from it
}

public class FlowDraftStep
{
    [Description("Component id the data leaves")] public string From { get; set; } = "";
    [Description("Component id the data arrives at; the same as From when the step is work inside one component")] public string To { get; set; } = "";
    [Description("What moves and why, at most 20 words, e.g. 'POST /messages {to, text}; saved with id'")] public string Note { get; set; } = "";
    [Description("1-3 word link label, used only if the diagram has no link between these two components")] public string? Label { get; set; }
}

// ---------- History ----------

public class Diff
{
    public List<string> Added { get; set; } = [];
    public List<string> Removed { get; set; } = [];
    public List<string> Changed { get; set; } = [];
    public List<string> AddedLinks { get; set; } = [];
    public List<string> ChangedLinks { get; set; } = [];
    public bool IsEmpty => Added.Count + Removed.Count + Changed.Count + AddedLinks.Count + ChangedLinks.Count == 0;
}

public class Revision
{
    public string Id { get; set; } = "";
    public string? ParentId { get; set; }
    public string Trigger { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public ArchitectureModel Model { get; set; } = new();
    public List<PatchOp> Patches { get; set; } = [];
    public Diff Diff { get; set; } = new();
    public List<string> Tradeoffs { get; set; } = [];
    public string? Variant { get; set; }               // the diagram tab that made it; null = the original
}

/// A diagram tab: a fork of the design with its own chat, constraints and head revision.
/// The open tab's chat/constraints/head live in Project.Messages/Constraints/CurrentRevisionId;
/// the fields here hold them only while the tab is closed (ProjectStore.SwitchVariant swaps them).
public class Variant
{
    public const string Original = "main";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? ForkedFrom { get; set; }            // the revision it started at; null for the original
    public string? CurrentRevisionId { get; set; }
    public List<ChatEntry> Messages { get; set; } = [];
    public List<Constraint> Constraints { get; set; } = [];
}

public class ChatEntry
{
    public string Role { get; set; } = "user";         // user | assistant
    public string Text { get; set; } = "";
    public string? About { get; set; }                 // selected component id
    public List<string> Bullets { get; set; } = [];
    public List<string> Tradeoffs { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public List<string> Focus { get; set; } = [];
    public string? Diagram { get; set; }               // mini Mermaid text
    public string? Detail { get; set; }
    public string? RevisionId { get; set; }
    public List<AdviceOption> Options { get; set; } = [];   // advise turns: the options compared
    public string? Recommendation { get; set; }
    public string? FlowId { get; set; }                // flow turns: the flow built
    public string? Route { get; set; }                 // question | advise | change | flow
    public bool RouteChosen { get; set; }              // true = you picked it (button/re-send), false = the Router did
    public List<ApiCall> Calls { get; set; } = [];     // every Foundry call made for this reply
    [JsonIgnore] public decimal Cost => Calls.Sum(c => c.Cost);
}

/// Advisor output: compares options for a design choice; never changes the model.
public class AdviceResponse
{
    [Description("2-3 realistic options")] public List<AdviceOption> Options { get; set; } = [];
    [Description("Which option and why, at most 20 words")] public string? Recommendation { get; set; }
    [Description("2-5 existing component ids the choice affects")] public List<string> Focus { get; set; } = [];
}

public class AdviceOption
{
    [Description("Short option name, e.g. 'Azure Redis'")] public string Name { get; set; } = "";
    [Description("At most 3, each at most 10 words")] public List<string> Pros { get; set; } = [];
    [Description("At most 3, each at most 10 words")] public List<string> Cons { get; set; } = [];
    [Description("How it fits the active constraints, at most 12 words, or null")] public string? Fit { get; set; }
    [Description("Change request the user can send to apply this option, e.g. 'Use Azure Redis to store look history'")]
    public string Request { get; set; } = "";
}

/// A side discussion on one topic, branched from a chat answer. It never changes the diagram itself;
/// "apply to main diagram" sends a change request through the normal chat and records the revision here.
public class DeepDive
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? StartRevisionId { get; set; }      // the main diagram when the dive began
    public string? VariantId { get; set; }            // the diagram tab it began in; null = the original
    public string Origin { get; set; } = "";          // the question + answer it branched from
    public string? Summary { get; set; }              // one line about the whole system, written with the opening
    public List<DeepDiveEntry> Messages { get; set; } = [];
    [JsonIgnore] public decimal Cost => Messages.Sum(m => m.Calls.Sum(c => c.Cost));
}

public class DeepDiveEntry
{
    public string Role { get; set; } = "user";        // user | assistant | applied | note (your own Markdown, sent to the agent as context)
    public string Text { get; set; } = "";            // assistant: Markdown (the short answer), may contain ```mermaid blocks
    public string? Question { get; set; }             // assistant, Q&A mode: your question, reframed (null = older long-form answer)
    public string? Deeper { get; set; }               // assistant: the "go deeper" expansion, Markdown
    public List<string> Next { get; set; } = [];      // assistant: suggested follow-up questions
    public string? RevisionId { get; set; }           // applied: the main-diagram revision it produced
    public List<ApiCall> Calls { get; set; } = [];
}

/// Deep-dive agent output in Q&A mode.
public class QaAnswer
{
    [Description("The user's message rewritten as one clear, specific question, in their voice, at most 25 words; keeps what they asked for (draw, compare, estimate)")]
    public string Question { get; set; } = "";
    [Description("Short Markdown answer: 3-6 bullets or at most 150 words; at most one small mermaid block or table; no headings")]
    public string Answer { get; set; } = "";
    [Description("2-3 questions the user would ask next, in their voice, each at most 12 words; never questions to the user")]
    public List<string> Next { get; set; } = [];
    [Description("Opening only: the topic in at most 6 words; otherwise null")]
    public string? Title { get; set; }
    [Description("Opening only: one sentence describing the whole system; otherwise null")]
    public string? Summary { get; set; }
}

/// One model call: tokens as reported by the API, cost estimated from Foundry:Prices (USD per 1M tokens).
public class ApiCall
{
    public string Agent { get; set; } = "";
    public string Deployment { get; set; } = "";
    public long InputTokens { get; set; }
    public long CachedInputTokens { get; set; }        // part of InputTokens, billed cheaper
    public long OutputTokens { get; set; }             // includes reasoning tokens
    public long ReasoningTokens { get; set; }
    public double Seconds { get; set; }
    public decimal Cost { get; set; }
}

public class Project
{
    public string Id { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public List<Constraint> Constraints { get; set; } = [];
    public List<Revision> Revisions { get; set; } = [];
    public List<ChatEntry> Messages { get; set; } = [];
    public string? CurrentRevisionId { get; set; }
    public string? Name { get; set; }                  // set by you in the Projects drawer; overrides the diagram name
    public string? Description { get; set; }           // 1-2 sentences, written by the Explainer after the first design; editable
    public bool LocalOnly { get; set; }                // never send anything to Foundry: the project is drawn and explained elsewhere and kept current by ⤒ Update
    public List<ApiCall> OtherCalls { get; set; } = []; // model calls not tied to a chat reply (description regenerate)
    public List<DeepDive> DeepDives { get; set; } = [];
    public List<Variant> Variants { get; set; } = [];  // empty until the first fork: then [original, forks…]
    public string? ActiveVariantId { get; set; }       // the open diagram tab; null = the original
    public List<string> TabOrder { get; set; } = [];   // canvas tabs you dragged: "v:{variant id}" / "d:{dive id}"; others follow by creation time

    [JsonIgnore] public Revision? Current => Revisions.FirstOrDefault(r => r.Id == CurrentRevisionId);
    [JsonIgnore] public ArchitectureModel Model => Current?.Model ?? new ArchitectureModel();
    [JsonIgnore] public IEnumerable<ApiCall> Calls => Messages.SelectMany(m => m.Calls).Concat(OtherCalls)
        .Concat(DeepDives.SelectMany(d => d.Messages.SelectMany(m => m.Calls)))
        .Concat(Variants.Where(v => !IsActive(v.Id)).SelectMany(v => v.Messages.SelectMany(m => m.Calls)));

    [JsonIgnore] public Variant? ActiveVariant => Variants.FirstOrDefault(v => IsActive(v.Id));
    public bool IsActive(string? variantId) => (variantId ?? Variant.Original) == (ActiveVariantId ?? Variant.Original);
    public Variant? VariantOf(string? id) => Variants.FirstOrDefault(v => v.Id == (id ?? Variant.Original));
    public string VariantName(string? id) => VariantOf(id)?.Name ?? "Original";

    /// The head revision of a tab (the open tab's is CurrentRevisionId).
    public Revision? HeadOf(string? variantId) =>
        IsActive(variantId) ? Current : Revisions.FirstOrDefault(r => r.Id == VariantOf(variantId)?.CurrentRevisionId);

    /// Constraints of a tab (the open tab's are Constraints).
    public List<Constraint> ConstraintsOf(string? variantId) => IsActive(variantId) ? Constraints : VariantOf(variantId)?.Constraints ?? [];

    /// The open tab's history: revisions it made, plus the ones before its fork point. In creation order.
    [JsonIgnore] public List<Revision> TabRevisions
    {
        get
        {
            if (Variants.Count == 0) return Revisions;
            var ancestors = new HashSet<string>();
            for (var r = Revisions.FirstOrDefault(x => x.Id == ActiveVariant?.ForkedFrom); r != null && ancestors.Add(r.Id);
                 r = Revisions.FirstOrDefault(x => x.Id == r.ParentId)) { }
            return Revisions.Where(r => IsActive(r.Variant) || ancestors.Contains(r.Id)).ToList();
        }
    }
    [JsonIgnore] public decimal Cost => Calls.Sum(c => c.Cost);

    /// Your name, else the diagram name, else the first request, else "New project".
    [JsonIgnore] public string Title =>
        !string.IsNullOrWhiteSpace(Name) ? Name
        : Revisions.LastOrDefault()?.Model.Name is { } n && n != "Untitled" ? n
        : Messages.FirstOrDefault(m => m.Role == "user")?.Text is { } t ? (t.Length > 40 ? t[..40] + "…" : t)
        : "New project";

    public HashSet<string> LockedIds() => Constraints
        .Where(c => c.Status == "active" && c.Kind == "existing" && c.ComponentId != null)
        .Select(c => c.ComponentId!).ToHashSet();
}
