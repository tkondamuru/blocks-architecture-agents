using System.Text.RegularExpressions;

namespace Blocks.Model;

/// Applies Architect patch ops to a copy of the model. Never mutates the input.
public static class PatchApplier
{
    public record Result(ArchitectureModel Model, List<string> Errors, Dictionary<string, string> Bindings);

    public static Result Apply(ArchitectureModel source, IEnumerable<PatchOp> patches)
    {
        var m = Json.Clone(source);
        var errors = new List<string>();
        var bindings = new Dictionary<string, string>(); // constraintId -> componentId

        foreach (var p in patches)
        {
            try { ApplyOne(m, p, bindings); }
            catch (PatchException ex) { errors.Add($"{p.Op}: {ex.Message}"); }
        }
        return new Result(m, errors, bindings);
    }

    static void ApplyOne(ArchitectureModel m, PatchOp p, Dictionary<string, string> bindings)
    {
        switch (p.Op)
        {
            case "addComponent":
            {
                var c = p.Component ?? throw new PatchException("component is required");
                c.Id = string.IsNullOrWhiteSpace(c.Id) ? Kebab(c.Name ?? "component") : Kebab(c.Id);
                if (m.Components.Any(x => x.Id == c.Id)) throw new PatchException($"component '{c.Id}' already exists");
                c.Name ??= c.Id;
                c.Type ??= "service";
                if (c.Boundary == "") c.Boundary = null;
                m.Components.Add(c);
                if (p.ConstraintId != null) bindings[p.ConstraintId] = c.Id;
                break;
            }
            case "updateComponent":
            {
                var c = FindComponent(m, p.Id);
                var s = p.Component ?? throw new PatchException("component (fields to set) is required");
                if (s.Name != null) c.Name = s.Name;
                if (s.Type != null) c.Type = s.Type;
                if (s.Tech != null) c.Tech = s.Tech;
                if (s.Notes != null) c.Notes = s.Notes;
                if (s.Boundary != null) c.Boundary = s.Boundary == "" ? null : s.Boundary;
                if (p.ConstraintId != null) bindings[p.ConstraintId] = c.Id!;
                break;
            }
            case "removeComponent":
                RemoveComponent(m, FindComponent(m, p.Id).Id!);
                break;
            case "mergeComponents":
            {
                var ids = p.Ids ?? throw new PatchException("ids are required");
                var parts = ids.Select(id => FindComponent(m, id)).ToList();
                var into = p.Component ?? new Component();
                into.Id = Kebab(into.Id ?? into.Name ?? string.Join("-", ids));
                into.Name ??= into.Id;
                into.Type ??= parts[0].Type;
                into.Boundary ??= parts[0].Boundary;
                var idSet = ids.ToHashSet();
                foreach (var conn in m.Connections)
                {
                    if (idSet.Contains(conn.From!)) conn.From = into.Id;
                    if (idSet.Contains(conn.To!)) conn.To = into.Id;
                }
                // drop self-loops and duplicates created by the merge
                var internalIds = m.Connections.Where(c => c.From == c.To).Select(c => c.Id!).ToHashSet();
                var dupIds = m.Connections.Where(c => !internalIds.Contains(c.Id!))
                    .GroupBy(c => (c.From, c.To, c.Kind)).SelectMany(g => g.Skip(1)).Select(c => c.Id!);
                RemoveConnections(m, internalIds.Concat(dupIds).ToHashSet());
                m.Components.RemoveAll(c => idSet.Contains(c.Id!));
                foreach (var s in m.Flows.SelectMany(f => f.Steps).Where(s => s.Node != null && idSet.Contains(s.Node)))
                    s.Node = into.Id;
                if (m.Components.Any(c => c.Id == into.Id)) throw new PatchException($"component '{into.Id}' already exists");
                m.Components.Add(into);
                break;
            }
            case "connect":
            {
                var c = p.Connection ?? throw new PatchException("connection is required");
                c.From = FindComponent(m, c.From).Id; c.To = FindComponent(m, c.To).Id;
                c.Kind ??= "sync";
                c.Id = string.IsNullOrWhiteSpace(c.Id) || m.Connections.Any(x => x.Id == c.Id) ? NextConnId(m) : c.Id;
                m.Connections.Add(c);
                break;
            }
            case "disconnect":
            {
                var ids = p.Id != null
                    ? [FindConnection(m, p.Id).Id!]
                    : m.Connections.Where(c => c.From == p.Connection?.From && c.To == p.Connection?.To).Select(c => c.Id!).ToList();
                if (ids.Count == 0) throw new PatchException("no matching connection");
                RemoveConnections(m, ids.ToHashSet());
                break;
            }
            case "updateConnection":
            {
                var c = FindConnection(m, p.Id);
                var s = p.Connection ?? throw new PatchException("connection (fields to set) is required");
                if (s.From != null) c.From = FindComponent(m, s.From).Id;
                if (s.To != null) c.To = FindComponent(m, s.To).Id;
                if (s.Kind != null) c.Kind = s.Kind;
                if (s.Protocol != null) c.Protocol = s.Protocol;
                if (s.Label != null) c.Label = s.Label;
                break;
            }
            case "addBoundary":
            {
                var b = p.Boundary ?? throw new PatchException("boundary is required");
                b.Id = Kebab(b.Id ?? b.Name ?? "boundary");
                if (m.Boundaries.Any(x => x.Id == b.Id)) throw new PatchException($"boundary '{b.Id}' already exists");
                b.Kind ??= "container";
                b.Name ??= b.Id;
                m.Boundaries.Add(b);
                break;
            }
            case "removeBoundary":
            {
                var b = m.Boundaries.FirstOrDefault(x => x.Id == p.Id) ?? throw new PatchException($"no boundary '{p.Id}'");
                m.Boundaries.Remove(b);
                foreach (var c in m.Components.Where(c => c.Boundary == b.Id)) c.Boundary = b.Parent;
                foreach (var child in m.Boundaries.Where(x => x.Parent == b.Id)) child.Parent = b.Parent;
                break;
            }
            case "moveToBoundary":
            {
                var target = string.IsNullOrEmpty(p.Value) ? null : p.Value;
                if (target != null && m.Boundaries.All(b => b.Id != target)) throw new PatchException($"no boundary '{target}'");
                foreach (var id in p.Ids ?? []) FindComponent(m, id).Boundary = target;
                break;
            }
            case "setFlow":
            {
                var f = p.Flow ?? throw new PatchException("flow is required");
                f.Id = Kebab(f.Id ?? f.Name ?? "flow");
                f.Name ??= f.Id;
                var at = m.Flows.FindIndex(x => x.Id == f.Id);   // replacing one keeps its place in the list
                if (at >= 0) m.Flows[at] = f; else m.Flows.Add(f);
                break;
            }
            case "removeFlow":
                if (m.Flows.RemoveAll(f => f.Id == p.Id) == 0) throw new PatchException($"no flow '{p.Id}'");
                break;
            case "setComplexity":
                m.Complexity = p.Value ?? m.Complexity;
                break;
            case "setName":
                m.Name = string.IsNullOrWhiteSpace(p.Value) ? m.Name : p.Value;
                break;
            default:
                throw new PatchException($"unknown op '{p.Op}'");
        }
    }

    static void RemoveComponent(ArchitectureModel m, string id)
    {
        m.Components.RemoveAll(c => c.Id == id);
        RemoveConnections(m, m.Connections.Where(c => c.From == id || c.To == id).Select(c => c.Id!).ToHashSet());
        foreach (var f in m.Flows)
            if (f.Steps.RemoveAll(s => s.Node == id) > 0) f.Stale = true;
    }

    static void RemoveConnections(ArchitectureModel m, HashSet<string> ids)
    {
        m.Connections.RemoveAll(c => ids.Contains(c.Id!));
        foreach (var f in m.Flows)
            if (f.Steps.RemoveAll(s => s.Conn != null && ids.Contains(s.Conn)) > 0) f.Stale = true;
    }

    // Exact id first, then the kebab form, so "Order API" finds "order-api".
    static Component FindComponent(ArchitectureModel m, string? id) =>
        m.Components.FirstOrDefault(c => c.Id == id)
        ?? (string.IsNullOrWhiteSpace(id) ? null : m.Components.FirstOrDefault(c => c.Id == Kebab(id)))
        ?? throw new PatchException($"no component '{id}'");

    static Connection FindConnection(ArchitectureModel m, string? id) =>
        m.Connections.FirstOrDefault(c => c.Id == id) ?? throw new PatchException($"no connection '{id}'");

    static string NextConnId(ArchitectureModel m)
    {
        var n = m.Connections.Count + 1;
        while (m.Connections.Any(c => c.Id == $"c{n}")) n++;
        return $"c{n}";
    }

    public static string Kebab(string s) =>
        Regex.Replace(Regex.Replace(s.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-"), "^-+|-+$", "") is { Length: > 0 } k ? k : "x";

    // ---------- Diff (code, not LLM) ----------

    public static Diff ComputeDiff(ArchitectureModel before, ArchitectureModel after)
    {
        var b = before.Components.ToDictionary(c => c.Id!);
        var a = after.Components.ToDictionary(c => c.Id!);
        var bl = before.Connections.ToDictionary(c => c.Id!);
        return new Diff
        {
            Added = a.Keys.Except(b.Keys).ToList(),
            Removed = b.Keys.Except(a.Keys).ToList(),
            Changed = a.Keys.Intersect(b.Keys).Where(k => Json.Write(a[k]) != Json.Write(b[k])).ToList(),
            AddedLinks = after.Connections.Where(c => !bl.ContainsKey(c.Id!)).Select(c => c.Id!).ToList(),
            ChangedLinks = after.Connections.Where(c => bl.TryGetValue(c.Id!, out var old) && Json.Write(old) != Json.Write(c))
                .Select(c => c.Id!).ToList(),
        };
    }
}

public class PatchException(string message) : Exception(message);
