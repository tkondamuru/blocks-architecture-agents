using System.Text;
using System.Text.RegularExpressions;

namespace Blocks.Model;

public record RenderOptions
{
    public ISet<string> Locked { get; init; } = new HashSet<string>();
    public Diff? Diff { get; init; }
    public ISet<string>? Focus { get; init; }       // highlight these components
    public bool OnlyFocus { get; init; }            // mini diagram: draw only the focus (+ neighbours if just one)
    public Flow? Flow { get; init; }                // number this flow's edges (and with OnlyFocus: draw only the flow)
    public string? ActiveLink { get; init; }        // "play flow" current step
    public string? Selected { get; init; }          // component clicked by the user
}

/// Model -> Mermaid flowchart text. Deterministic: the LLM never writes diagram syntax.
public static class MermaidRenderer
{
    public static string NodeId(string id) => "n_" + Regex.Replace(id, "[^A-Za-z0-9]", "_");
    static string BoundaryId(string id) => "b_" + Regex.Replace(id, "[^A-Za-z0-9]", "_");

    public static string? Render(ArchitectureModel m, RenderOptions o)
    {
        var (nodes, links) = Select(m, o);
        if (nodes.Count == 0) return null;

        var sb = new StringBuilder();
        sb.AppendLine("---\nconfig:\n  look: handDrawn\n  handDrawnSeed: 7\n  theme: neutral\n---");
        sb.AppendLine("flowchart LR");

        // boundaries (nested) that contain at least one drawn node
        var byId = m.Boundaries.ToDictionary(b => b.Id!);
        var used = new HashSet<string>();
        foreach (var c in nodes.Where(c => c.Boundary != null))
            for (var b = c.Boundary; b != null && byId.ContainsKey(b) && used.Add(b); b = byId[b].Parent) { }

        void WriteNodes(string? boundary, string indent)
        {
            foreach (var b in m.Boundaries.Where(b => b.Parent == boundary && used.Contains(b.Id!)))
            {
                sb.AppendLine($"{indent}subgraph {BoundaryId(b.Id!)}[\"{Esc(b.Name)}\"]");
                WriteNodes(b.Id, indent + "  ");
                sb.AppendLine($"{indent}end");
            }
            foreach (var c in nodes.Where(c => (c.Boundary != null && byId.ContainsKey(c.Boundary) ? c.Boundary : null) == boundary))
                sb.AppendLine(indent + Node(c, o.Locked.Contains(c.Id!)));
        }
        WriteNodes(null, "  ");

        // edges
        var stepNo = o.Flow?.Steps.Select((s, i) => (s.Conn, i)).GroupBy(x => x.Conn!).ToDictionary(g => g.Key, g => g.First().i + 1) ?? [];
        var linkStyles = new List<string>();
        for (var i = 0; i < links.Count; i++)
        {
            var l = links[i];
            var arrow = l.Kind switch { "async" => "-.->", "stream" => "==>", _ => "-->" };
            var parts = new List<string?>();
            if (stepNo.TryGetValue(l.Id!, out var n)) parts.Add($"{n}.");
            parts.Add(l.Label);
            // "HTTPS requests" + "HTTPS" would read "HTTPS requests HTTPS": add the protocol only when the label lacks it
            if (string.IsNullOrWhiteSpace(l.Label) || !l.Label.Contains(l.Protocol ?? "", StringComparison.OrdinalIgnoreCase))
                parts.Add(l.Protocol);
            var label = string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
            sb.AppendLine(label.Length > 0
                ? $"  {NodeId(l.From!)} {arrow}|\"{Esc(label)}\"| {NodeId(l.To!)}"
                : $"  {NodeId(l.From!)} {arrow} {NodeId(l.To!)}");

            if (l.Id == o.ActiveLink) linkStyles.Add($"  linkStyle {i} stroke:#1f6feb,stroke-width:4px");
            else if (o.Diff?.AddedLinks.Contains(l.Id!) == true) linkStyles.Add($"  linkStyle {i} stroke:#2e8b57,stroke-width:3px");
            else if (o.Diff?.ChangedLinks.Contains(l.Id!) == true) linkStyles.Add($"  linkStyle {i} stroke:#d39e00,stroke-width:3px");
            else if (o.Focus is { Count: > 0 } f && !o.OnlyFocus && !(f.Contains(l.From!) && f.Contains(l.To!)))
                linkStyles.Add($"  linkStyle {i} stroke:#ccc");
        }
        sb.AppendLine(string.Join("\n", linkStyles));

        // node classes
        sb.AppendLine("  classDef locked fill:#e6e6e6,stroke:#777,color:#444");
        sb.AppendLine("  classDef added fill:#dcf5dc,stroke:#2e8b57");
        sb.AppendLine("  classDef changed fill:#fff1cc,stroke:#d39e00");
        sb.AppendLine("  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px");
        sb.AppendLine("  classDef dim opacity:0.35");
        sb.AppendLine("  classDef selected stroke:#c2185b,stroke-width:3px");
        foreach (var c in nodes)
        {
            var cls = ClassFor(c.Id!, o);
            if (cls != null) sb.AppendLine($"  class {NodeId(c.Id!)} {cls}");
        }
        return sb.ToString();
    }

    static (List<Component>, List<Connection>) Select(ArchitectureModel m, RenderOptions o)
    {
        if (!o.OnlyFocus) return (m.Components, m.Connections);

        HashSet<string> keep;
        List<Connection> links;
        if (o.Flow != null)
        {
            var conns = o.Flow.Steps.Select(s => s.Conn).ToHashSet();
            links = m.Connections.Where(c => conns.Contains(c.Id)).ToList();
            keep = links.SelectMany(l => new[] { l.From!, l.To! }).ToHashSet();
        }
        else
        {
            keep = (o.Focus ?? new HashSet<string>()).ToHashSet();
            if (keep.Count == 1)
                foreach (var l in m.Connections.Where(l => keep.Contains(l.From!) || keep.Contains(l.To!)).ToList())
                { keep.Add(l.From!); keep.Add(l.To!); }
            links = m.Connections.Where(l => keep.Contains(l.From!) && keep.Contains(l.To!)).ToList();
        }
        return (m.Components.Where(c => keep.Contains(c.Id!)).ToList(), links);
    }

    static string? ClassFor(string id, RenderOptions o)
    {
        if (id == o.Selected) return "selected";
        if (o.Focus is { Count: > 0 } f)
            return f.Contains(id) ? (o.OnlyFocus ? null : "focus") : "dim";
        if (o.Locked.Contains(id)) return "locked";
        if (o.Diff?.Added.Contains(id) == true) return "added";
        return o.Diff?.Changed.Contains(id) == true ? "changed" : null;
    }

    static string Node(Component c, bool locked)
    {
        var name = (locked ? "🔒 " : "") + Esc(c.Name ?? c.Id);
        var label = string.IsNullOrWhiteSpace(c.Tech) ? $"\"{name}\"" : $"\"{name}<br/><small>{Esc(c.Tech)}</small>\"";
        var id = NodeId(c.Id!);
        return c.Type switch
        {
            "client" => $"{id}([{label}])",
            "database" or "cache" or "storage" => $"{id}[({label})]",
            "queue" => $"{id}(({label}))",
            "external" => $"{id}[[{label}]]",
            _ => $"{id}[{label}]",
        };
    }

    static string Esc(string? s) => (s ?? "").Replace("\"", "#quot;").Replace("\r", " ").Replace("\n", " ").Replace("<", "#lt;").Replace(">", "#gt;");
}
