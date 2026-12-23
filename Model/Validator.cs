namespace Blocks.Model;

/// Integrity + constraint checks, in code. Errors block a revision; warnings are shown only.
public static class Validator
{
    public record Result(List<string> Errors, List<string> Warnings)
    {
        public bool Ok => Errors.Count == 0;
    }

    public static Result Validate(ArchitectureModel before, ArchitectureModel after, IReadOnlyList<Constraint> constraints)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var ids = after.Components.Select(c => c.Id!).ToList();
        var idSet = ids.ToHashSet();
        var boundaryIds = after.Boundaries.Select(b => b.Id!).ToHashSet();
        var connIds = after.Connections.Select(c => c.Id!).ToHashSet();

        // ---- integrity ----
        foreach (var dup in ids.GroupBy(x => x).Where(g => g.Count() > 1)) errors.Add($"Duplicate component id '{dup.Key}'.");
        foreach (var c in after.Components)
        {
            if (!Vocab.ComponentTypes.Contains(c.Type)) errors.Add($"Component '{c.Id}' has unknown type '{c.Type}'.");
            if (c.Boundary != null && !boundaryIds.Contains(c.Boundary)) errors.Add($"Component '{c.Id}' is in unknown boundary '{c.Boundary}'.");
        }
        foreach (var c in after.Connections)
        {
            if (!idSet.Contains(c.From!) || !idSet.Contains(c.To!)) errors.Add($"Connection '{c.Id}' points to a missing component ({c.From} -> {c.To}).");
            if (!Vocab.ConnectionKinds.Contains(c.Kind)) errors.Add($"Connection '{c.Id}' has unknown kind '{c.Kind}'.");
        }
        foreach (var b in after.Boundaries)
            if (b.Parent != null && !boundaryIds.Contains(b.Parent)) errors.Add($"Boundary '{b.Id}' has unknown parent '{b.Parent}'.");
        foreach (var f in after.Flows)
            foreach (var s in f.Steps)
                if (s.Conn == null ? !idSet.Contains(s.Node ?? "") : !connIds.Contains(s.Conn))
                    errors.Add(s.Conn == null ? $"Flow '{f.Id}' uses missing component '{s.Node}'." : $"Flow '{f.Id}' uses missing connection '{s.Conn}'.");
        if (!Vocab.Complexity.Contains(after.Complexity)) errors.Add($"Unknown complexity '{after.Complexity}'.");

        // ---- constraints ----
        var oldById = before.Components.ToDictionary(c => c.Id!);
        foreach (var k in constraints.Where(k => k.Status == "active"))
        {
            switch (k.Kind)
            {
                case "existing" when k.ComponentId == null:
                    warnings.Add($"Existing system '{k.Text}' ({k.Id}) is not on the diagram yet.");
                    break;
                case "existing":
                    var now = after.Components.FirstOrDefault(c => c.Id == k.ComponentId);
                    if (now == null) errors.Add($"Constraint {k.Id} '{k.Text}': locked component '{k.ComponentId}' must not be removed or merged.");
                    else if (oldById.TryGetValue(k.ComponentId, out var old) && old.Tech != now.Tech)
                        errors.Add($"Constraint {k.Id} '{k.Text}': locked component '{k.ComponentId}' must keep tech '{old.Tech}'.");
                    break;
                case "must-not" when !string.IsNullOrWhiteSpace(k.MatchTech):
                    foreach (var c in after.Components.Where(c => Matches(c, k.MatchTech)))
                        errors.Add($"Constraint {k.Id} '{k.Text}': component '{c.Id}' uses '{c.Tech}'.");
                    foreach (var c in after.Connections.Where(c => Matches(c, k.MatchTech)))
                        errors.Add($"Constraint {k.Id} '{k.Text}': connection '{c.Id}' uses '{c.Protocol}'.");
                    break;
                // A technology can be a component (Redis) or a protocol on a connection (REST, gRPC): either satisfies it.
                case "must-use" when !string.IsNullOrWhiteSpace(k.MatchTech) && after.Components.Count > 0:
                    if (!after.Components.Any(c => Matches(c, k.MatchTech)) && !after.Connections.Any(c => Matches(c, k.MatchTech)))
                        errors.Add($"Constraint {k.Id} '{k.Text}': no component or connection uses '{k.MatchTech}'.");
                    break;
            }
        }
        return new Result(errors, warnings);
    }

    static bool Matches(Component c, string? term) =>
        term != null && ((c.Tech ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)
                         || (c.Name ?? "").Contains(term, StringComparison.OrdinalIgnoreCase));

    static bool Matches(Connection c, string? term) =>
        term != null && (c.Protocol ?? "").Contains(term, StringComparison.OrdinalIgnoreCase);
}
