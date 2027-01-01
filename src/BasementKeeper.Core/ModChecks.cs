using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public enum IssueLevel { Note, Warning, Problem }

/// <param name="Short">A few words for the list.</param>
/// <param name="Other">The installed mod it is about, if any.</param>
public sealed record Issue(IssueLevel Level, string Short, string Text, Mod? Other = null, string? MissingId = null);

public enum RequirementState { On, Off, Missing }
public sealed record Requirement(string Id, string Title, RequirementState State, Mod? Mod);

public sealed partial class ModChecks(CommunityRules rules, Func<Mod, IReadOnlyList<RequiredItem>?> fromSteam)
{
    [GeneratedRegex(@"\[(h[1-6]|b)\][^\[\n]*incompatib[^\[\n]*\[/\1\](.*?)(?=\[h[1-6]\]|\z)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex IncompatibleSection();
    [GeneratedRegex(@"filedetails/\?id=(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex WorkshopLink();

    /// <summary>Workshop IDs the author lists under an "incompatible" heading.</summary>
    public static IReadOnlyList<string> SaidIncompatible(string description) =>
        [.. IncompatibleSection().Matches(description).SelectMany(s => WorkshopLink().Matches(s.Groups[2].Value)).Select(l => l.Groups[1].Value).Distinct()];

    public IEnumerable<string> RequiredIds(Mod mod) => (fromSteam(mod)?.Select(r => r.Id) ?? []).Concat(rules.For(mod)?.Requires ?? []).Distinct();

    public IReadOnlyList<Requirement> RequirementsOf(Mod mod, IReadOnlyList<Mod> installed, LaunchMode mode)
    {
        var titles = fromSteam(mod)?.ToDictionary(r => r.Id, r => r.Title) ?? [];
        return [.. RequiredIds(mod).Select(id =>
        {
            if (id == SteamRequirements.RepentogonId) return new Requirement(id, "REPENTOGON", mode == LaunchMode.Repentogon ? RequirementState.On : RequirementState.Off, null);
            var have = installed.Where(m => rules.Covers(m.WorkshopId, id)).OrderByDescending(m => m.Enabled).FirstOrDefault();
            return new Requirement(id, have?.DisplayName ?? ModScanner.CleanName(titles.GetValueOrDefault(id, $"Workshop item {id}")),
                have is null ? RequirementState.Missing : have.Enabled ? RequirementState.On : RequirementState.Off, have);
        }).Where(r => r.State != RequirementState.Missing || titles.GetValueOrDefault(r.Id) != "")];   // nobody can install what Steam no longer has
    }

    /// <summary>What is wrong with the mods that are on, by folder, worst first.</summary>
    /// <param name="order">All installed mods in load order.</param>
    public IReadOnlyDictionary<string, IReadOnlyList<Issue>> Find(IReadOnlyList<Mod> order, IReadOnlyList<Overlap> overlaps, LaunchMode mode)
    {
        var place = order.Select((m, i) => (m.Folder, i)).ToDictionary(p => p.Folder, p => p.i, StringComparer.OrdinalIgnoreCase);
        var found = order.ToDictionary(m => m.Folder, _ => new List<Issue>(), StringComparer.OrdinalIgnoreCase);
        var on = order.Where(m => m.Enabled).ToList();

        foreach (var mod in on)
        {
            foreach (var need in RequirementsOf(mod, order, mode))
            {
                if (need.State == RequirementState.Missing)
                    Add(mod, new(IssueLevel.Problem, $"Needs {need.Title}", $"It needs {need.Title}, which isn't installed.", MissingId: need.Id));
                else if (need.State == RequirementState.Off)
                    Add(mod, new(IssueLevel.Problem, $"Needs {need.Title}", need.Mod is null ? "It needs REPENTOGON, but you launch Vanilla." : $"It needs {need.Title}, which is off.", need.Mod));
                else if (need.Mod is { } lib && place[lib.Folder] > place[mod.Folder])
                    Add(mod, new(IssueLevel.Warning, $"Loads before {lib.DisplayName}", $"It loads before {lib.DisplayName}, which it needs.", lib));
            }
            foreach (var id in SaidIncompatible(mod.Description))
                foreach (var other in on.Where(m => m.WorkshopId == id && m != mod))
                {
                    Add(mod, new(IssueLevel.Problem, $"Clashes with {other.DisplayName}", $"Its author says it doesn't work with {other.DisplayName}.", other));
                    Add(other, new(IssueLevel.Problem, $"Clashes with {mod.DisplayName}", $"The author of {mod.DisplayName} says the two don't work together.", mod));
                }
        }
        foreach (var (a, b, files) in overlaps.Where(o => o.A.Enabled && o.B.Enabled))
        {
            var what = files.Count == 1 ? $"replace {files[0]}" : $"replace the same {files.Count} files, such as {files[0]}";
            Add(a, new(IssueLevel.Note, $"Overlaps {b.DisplayName}", $"This mod and {b.DisplayName} both {what}. Only one version can show.", b));
            Add(b, new(IssueLevel.Note, $"Overlaps {a.DisplayName}", $"This mod and {a.DisplayName} both {what}. Only one version can show.", a));
        }
        return found.ToDictionary(f => f.Key, f => (IReadOnlyList<Issue>)[.. f.Value.OrderByDescending(i => i.Level)], StringComparer.OrdinalIgnoreCase);

        void Add(Mod mod, Issue issue) { if (found.TryGetValue(mod.Folder, out var list) && !list.Contains(issue)) list.Add(issue); }
    }
}
