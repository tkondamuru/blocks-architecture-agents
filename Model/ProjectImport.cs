using System.Text.Json;

namespace Blocks.Model;

/// What an import file carries: enough to rebuild a project without calling any model.
/// Lives in a Markdown file as a hidden block (<!-- blocks:import … -->), so the same file is a readable note
/// and an importable project. A plain .json file of this shape, or a bare model (⤓ JSON), works too.
public class ProjectImport
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public bool? LocalOnly { get; set; }                         // true: the project never calls Foundry (explained by your own agents)
    public List<Constraint> Constraints { get; set; } = [];
    public List<ImportRevision> Revisions { get; set; } = [];   // replayed in order: r1, r2, … (the story of the design)
    public List<DeepDive> DeepDives { get; set; } = [];         // notes and Q&A; they start at the last revision

    public const string Start = "<!-- blocks:import";
    public const string End = "-->";

    /// The import block for an exported note: the revision on screen, active constraints, and the deep dives without their costs.
    public static string Block(Project p)
    {
        var data = new ProjectImport
        {
            Title = p.Title,
            Description = p.Description,
            LocalOnly = p.LocalOnly ? true : null,
            Constraints = p.Constraints.Where(c => c.Status == "active").ToList(),
            Revisions = p.Current is { } r ? [new ImportRevision { Trigger = "Imported from export", Model = r.Model }] : [],
            DeepDives = p.DeepDives.Select(d => Json.Clone(d)).ToList(),
        };
        foreach (var e in data.DeepDives.SelectMany(d => d.Messages)) e.Calls = [];
        // the default encoder writes '>' as \u003E, so the JSON can never close the comment early
        return $"{Start}\n{Json.Write(data)}\n{End}";
    }

    /// Reads a Markdown note with an import block, an import JSON, or a bare model JSON. Throws with a readable message.
    public static ProjectImport Parse(string text)
    {
        var json = text.Trim();
        // the marker counts only on a line of its own (a note that merely mentions it, like the README, is not an import file)
        var marker = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^<!-- blocks:import[ \t]*\r?$");
        if (marker.Success)
        {
            var from = marker.Index + marker.Length;
            var end = text.IndexOf("\n" + End, from, StringComparison.Ordinal);
            if (end < 0) throw new FormatException("The import block has no closing -->.");
            json = text[from..end].Trim();
        }
        else if (!json.StartsWith('{'))
            throw new FormatException("This Markdown has no Blocks import block. Export a project with ⤓ Markdown, or use a file made for import.");

        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            if (root.TryGetProperty("components", out _))   // a bare model from ⤓ JSON
            {
                var model = root.Deserialize<ArchitectureModel>(Json.Options)!;
                return new ProjectImport { Title = model.Name, Revisions = [new ImportRevision { Trigger = "Imported model", Model = model }] };
            }
            var data = root.Deserialize<ProjectImport>(Json.Options) ?? new();
            if (data.Revisions.Count == 0) throw new FormatException("The file has no revisions (no diagram to import).");
            return data;
        }
        catch (JsonException ex) { throw new FormatException($"The import JSON doesn't parse: {ex.Message}"); }
    }
}

public class ImportRevision
{
    public string Trigger { get; set; } = "Imported";
    public ArchitectureModel Model { get; set; } = new();
    public List<string> Tradeoffs { get; set; } = [];
}
