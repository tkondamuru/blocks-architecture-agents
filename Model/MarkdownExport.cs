using System.Text;

namespace Blocks.Model;

/// One project as a study note: diagram, parts, constraints, flows, decisions and what was asked.
/// Plain Markdown + Mermaid, so it reads in Obsidian, on GitHub, or in any editor with a Mermaid preview.
public static class MarkdownExport
{
    public static string Write(Project p)
    {
        var m = p.Model;
        var sb = new StringBuilder();
        string Name(string? id) => m.Components.FirstOrDefault(c => c.Id == id)?.Name ?? id ?? "?";

        // Obsidian shows this block as note properties; GitHub as a small table
        sb.AppendLine("---");
        sb.AppendLine($"title: \"{Yaml(p.Title)}\"");
        if (p.Description != null) sb.AppendLine($"description: \"{Yaml(p.Description)}\"");
        if (p.ActiveVariant is { } v) sb.AppendLine($"variant: \"{Yaml(v.Name)}\"");
        sb.AppendLine($"revision: {p.CurrentRevisionId ?? "none"}");
        sb.AppendLine($"complexity: {m.Complexity}");
        sb.AppendLine($"created: {p.CreatedAt:yyyy-MM-dd}");
        sb.AppendLine($"exported: {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"cost-usd: {p.Cost:0.000}");
        sb.AppendLine("tags: [architecture, blocks]");
        sb.AppendLine("---").AppendLine();

        sb.AppendLine($"# {p.Title}").AppendLine();
        if (p.Description != null) sb.AppendLine($"> {p.Description}").AppendLine();
        if (p.ActiveVariant is { } av)
            sb.AppendLine($"_Design tab: **{av.Name}**" + (av.ForkedFrom != null ? $", forked from {av.ForkedFrom}" : "")
                          + (p.Variants.Count > 1 ? $". Other tabs: {string.Join(", ", p.Variants.Where(x => x != av).Select(x => x.Name))}" : "") + "._").AppendLine();

        if (m.Components.Count > 0)
        {
            sb.AppendLine("## Diagram").AppendLine();
            Mermaid(sb, MermaidRenderer.Render(m, new RenderOptions { Locked = p.LockedIds() }));

            sb.AppendLine("## Components").AppendLine();
            sb.AppendLine("| Component | Type | Tech | Boundary |").AppendLine("|---|---|---|---|");
            var locked = p.LockedIds();
            foreach (var c in m.Components)
                sb.AppendLine($"| {(locked.Contains(c.Id!) ? "🔒 " : "")}{Cell(c.Name)} | {c.Type} | {Cell(c.Tech)} | {Cell(m.Boundaries.FirstOrDefault(b => b.Id == c.Boundary)?.Name)} |");
            sb.AppendLine();

            sb.AppendLine("## Connections").AppendLine();
            sb.AppendLine("| From | To | Kind | Label | Protocol |").AppendLine("|---|---|---|---|---|");
            foreach (var c in m.Connections)
                sb.AppendLine($"| {Cell(Name(c.From))} | {Cell(Name(c.To))} | {c.Kind} | {Cell(c.Label)} | {Cell(c.Protocol)} |");
            sb.AppendLine();
        }

        var constraints = p.Constraints.Where(c => c.Status == "active").ToList();
        if (constraints.Count > 0)
        {
            sb.AppendLine("## Constraints").AppendLine();
            foreach (var c in constraints)
                sb.AppendLine($"- **{c.Kind}**: {c.Text}" + (c.ComponentId != null ? $" (🔒 {Name(c.ComponentId)})" : "")
                              + (c.MatchTech != null ? $" (matches “{c.MatchTech}”)" : ""));
            sb.AppendLine();
        }

        if (m.Flows.Count > 0)
        {
            sb.AppendLine("## Flows").AppendLine();
            foreach (var f in m.Flows)
            {
                sb.AppendLine($"### {f.Name}{(f.Stale ? " ⚠ stale" : "")}").AppendLine();
                Mermaid(sb, MermaidRenderer.Render(m, new RenderOptions { OnlyFocus = true, Flow = f, Locked = p.LockedIds() }));
                for (var i = 0; i < f.Steps.Count; i++)
                {
                    var s = f.Steps[i];
                    var c = m.Connections.FirstOrDefault(x => x.Id == s.Conn);
                    var (from, to) = c == null ? ("?", "?") : s.Reverse ? (Name(c.To), Name(c.From)) : (Name(c.From), Name(c.To));
                    var title = s.Node != null ? $"inside {Name(s.Node)}" : $"{from} → {to}";
                    sb.AppendLine($"{i + 1}. **{title}**" + (string.IsNullOrWhiteSpace(s.Note) ? "" : $": {s.Note}"));
                }
                sb.AppendLine();
            }
        }

        // decisions: every revision up to the one on screen, with its trade-offs
        var chain = new List<Revision>();
        for (var r = p.Current; r != null; r = p.Revisions.FirstOrDefault(x => x.Id == r.ParentId)) chain.Insert(0, r);
        if (chain.Count > 0)
        {
            sb.AppendLine("## Decisions").AppendLine();
            foreach (var r in chain)
            {
                var d = r.Diff;
                var change = d.IsEmpty ? "" : $" _(+{d.Added.Count} ~{d.Changed.Count} −{d.Removed.Count})_";
                sb.AppendLine($"- **{r.Id}** {r.Trigger}{change}");
                foreach (var t in r.Tradeoffs) sb.AppendLine($"  - ⚖ {t}");
            }
            sb.AppendLine();
        }

        // what was asked: explanations and compared options (changes are already under Decisions)
        var notes = new StringBuilder();
        for (var i = 1; i < p.Messages.Count; i++)
        {
            var a = p.Messages[i];
            var q = p.Messages[i - 1];
            if (a.Role != "assistant" || q.Role != "user" || a.RevisionId != null) continue;
            if (a.Options.Count > 0)
            {
                notes.AppendLine($"### {Line(q.Text)}").AppendLine();
                notes.AppendLine("| Option | Pros | Cons |").AppendLine("|---|---|---|");
                foreach (var o in a.Options)
                    notes.AppendLine($"| **{Cell(o.Name)}** | {Cell(string.Join("; ", o.Pros))} | {Cell(string.Join("; ", o.Cons))} |");
                notes.AppendLine();
                if (a.Recommendation != null) notes.AppendLine($"★ {a.Recommendation}").AppendLine();
            }
            else if (a.Bullets.Count > 0)
            {
                notes.AppendLine($"### {Line(q.Text)}").AppendLine();
                foreach (var b in a.Bullets) notes.AppendLine($"- {b}");
                if (a.Detail != null) notes.AppendLine().AppendLine(a.Detail);
                notes.AppendLine();
            }
        }
        if (notes.Length > 0) sb.AppendLine("## Questions and answers").AppendLine().Append(notes);

        if (p.DeepDives.Count > 0)
        {
            sb.AppendLine("## Deep dives").AppendLine();
            foreach (var d in p.DeepDives)
            {
                sb.AppendLine($"### {d.Title}").AppendLine();
                var latest = p.Revisions.LastOrDefault()?.Id;
                sb.AppendLine($"_Started {d.CreatedAt:yyyy-MM-dd} at {d.StartRevisionId ?? "no revision"}"
                              + (latest != null && latest != d.StartRevisionId ? $"; the design is now at {latest}" : "") + "._").AppendLine();
                if (d.Summary != null) sb.AppendLine($"> {d.Summary}").AppendLine();
                var n = 0;
                for (var i = 0; i < d.Messages.Count; i++)
                {
                    var e = d.Messages[i];
                    if (e.Role == "user")
                    {
                        // Q&A cards show the reframed question; your own words go under it
                        if (i + 1 < d.Messages.Count && d.Messages[i + 1].Question != null) continue;
                        sb.AppendLine($"> **Q:** {e.Text.Replace("\r", "").Replace("\n", " ")}").AppendLine();
                    }
                    else if (e.Role == "note")
                    {
                        // an Obsidian callout; other viewers show a plain quote
                        sb.AppendLine("> [!note] 📝 My note");
                        foreach (var line in Demote(e.Text, 2).TrimEnd().Split('\n')) sb.AppendLine("> " + line.TrimEnd('\r'));
                        sb.AppendLine();
                    }
                    else if (e.Role == "applied") sb.AppendLine($"↪ **Applied to the design** ({e.RevisionId ?? "no change made"}): {e.Text}").AppendLine();
                    else if (e.Question != null)
                    {
                        sb.AppendLine($"#### Q{++n}. {e.Question}").AppendLine();
                        if (i > 0 && d.Messages[i - 1].Role == "user")
                            sb.AppendLine($"_You asked: “{d.Messages[i - 1].Text.Replace("\r", "").Replace("\n", " ")}”_").AppendLine();
                        sb.AppendLine(Demote(e.Text, 2)).AppendLine();
                        if (e.Deeper != null) sb.AppendLine("**Deeper**").AppendLine().AppendLine(Demote(e.Deeper, 1)).AppendLine();
                    }
                    else sb.AppendLine(Demote(e.Text)).AppendLine();
                }
            }
        }

        sb.AppendLine("---").AppendLine($"_Exported from Blocks, project `{p.Id}`. Import this file in Blocks (Projects → ⤒ Import) to get the diagram, flows, constraints and deep dives back._");
        if (p.Current != null) sb.AppendLine().AppendLine(ProjectImport.Block(p));
        return sb.ToString();
    }

    /// Mermaid block without our front-matter config (hand-drawn look): plain flowcharts render in every viewer.
    static void Mermaid(StringBuilder sb, string? text)
    {
        if (text == null) return;
        if (text.StartsWith("---")) text = text[(text.IndexOf("---", 3, StringComparison.Ordinal) + 3)..].TrimStart();
        sb.AppendLine("```mermaid").Append(text.TrimEnd()).AppendLine().AppendLine("```").AppendLine();
    }

    /// Deep-dive answers use ###/####; push them one level down so they sit under the dive's own ### heading.
    static string Demote(string md, int levels = 1)
    {
        if (levels > 1) md = Demote(md, levels - 1);
        md = MermaidRenderer.TidyAgentMermaid(md);
        var inCode = false;
        var lines = md.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].TrimStart().StartsWith("```")) inCode = !inCode;
            else if (!inCode && lines[i].StartsWith('#') && !lines[i].StartsWith("######")) lines[i] = "#" + lines[i];
        }
        return string.Join("\n", lines).TrimEnd();
    }

    static string Cell(string? s) => (s ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    static string Line(string s) => (s.Length > 100 ? s[..100] + "…" : s).Replace("\r", " ").Replace("\n", " ");
    static string Yaml(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

    /// A file name Windows and Obsidian both accept.
    public static string FileName(Project p)
    {
        var bad = Path.GetInvalidFileNameChars().Concat("#^[]|".ToCharArray()).ToHashSet();
        var name = new string(p.Title.Select(ch => bad.Contains(ch) ? ' ' : ch).ToArray()).Trim();
        return (name.Length == 0 ? p.Id : name) + ".md";
    }
}
