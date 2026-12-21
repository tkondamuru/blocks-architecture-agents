using Blocks.Model;

namespace Blocks.Components;

/// Small display helpers shared by the page and its panels.
public static class Ui
{
    // Canvas zoom steps: finer below 100% so large diagrams fit.
    static readonly double[] ZoomSteps = [0.25, 0.4, 0.5, 0.75, 1, 1.25, 1.5, 2, 3, 4];
    public static double ZoomIn(double z) => ZoomSteps.FirstOrDefault(s => s > z + 0.001, ZoomSteps[^1]);
    public static double ZoomOut(double z) => ZoomSteps.LastOrDefault(s => s < z - 0.001, ZoomSteps[0]);

    public static string Usd(decimal v) => v == 0 ? "$0" : v < 0.01m ? $"${v:0.0000}" : $"${v:0.000}";

    public static string Name(ArchitectureModel m, string id) => m.Components.FirstOrDefault(c => c.Id == id)?.Name ?? id;

    /// "From → To" for a flow step, following the data (a reverse step walks its link against the arrow).
    public static string StepTitle(ArchitectureModel m, FlowStep s)
    {
        if (s.Node != null) return $"inside {Name(m, s.Node)}";
        var c = m.Connections.FirstOrDefault(c => c.Id == s.Conn);
        if (c == null) return "?";
        var (from, to) = s.Reverse ? (c.To!, c.From!) : (c.From!, c.To!);
        return $"{Name(m, from)} → {Name(m, to)}";
    }

    /// Routes a message can take; the label is what the user sees in "re-send as".
    public static readonly (string Route, string Label)[] Routes =
        [("question", "Explain"), ("advise", "Compare options"), ("change", "Change diagram"), ("flow", "Build flow")];

    /// Which agent actually answered this reply.
    public static string Agent(ChatEntry r) => r.Route switch
    {
        "question" => "Explainer",
        "advise" => "Advisor",
        "flow" => "Flow agent",
        "change" when r.RevisionId == null && r.Errors.Count == 0 => "Architect (no change) → Explainer",
        "change" => "Architect → Explainer",
        _ => "?",
    };
}
