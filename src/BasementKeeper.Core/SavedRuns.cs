using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

/// <summary>What is different from when the run was saved. Isaac deletes a run that it can't load with the mods of now.</summary>
/// <param name="NowOff">Folders of mods that were on.</param>
/// <param name="NowOn">Folders of mods that were off.</param>
public sealed record RunChanges(IReadOnlyList<int> Slots, IReadOnlyList<string> NowOff, IReadOnlyList<string> NowOn, bool Reordered);

/// <summary>Remembers which mods belong to each saved run, from the moment the app first sees that run.</summary>
public sealed partial class SavedRuns(string dataDir)
{
    private sealed record Run(string Hash, List<string> Mods);
    private readonly string file = Path.Combine(dataDir, "saved-runs.json");

    [GeneratedRegex(@"^rep\+gamestate(\d)\.dat$", RegexOptions.IgnoreCase)]
    private static partial Regex RunName();

    /// <summary>Null if every saved run still fits the mods.</summary>
    public RunChanges? Check(GamePaths paths, string? accountId, IReadOnlyList<Mod> mods)
    {
        string[] dirs = [.. accountId is null ? Array.Empty<string>() : [SaveBackups.CloudDir(paths, accountId)], paths.DocsDir];
        var found = dirs.Where(Directory.Exists).SelectMany(Directory.EnumerateFiles).Where(f => RunName().IsMatch(Path.GetFileName(f))).ToList();
        var known = JsonFile.Load(file, new Dictionary<string, Run>());
        List<string> now = [.. LoadOrder.Current(mods.Where(m => m.Enabled)).Select(m => m.Folder)];

        var next = new Dictionary<string, Run>();
        var (slots, off, on, reordered) = (new SortedSet<int>(), new List<string>(), new List<string>(), false);
        foreach (var path in found)
        {
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            var run = known.GetValueOrDefault(path) is { } old && old.Hash == hash ? old : new Run(hash, now);
            next[path] = run;
            if (run.Mods.SequenceEqual(now, StringComparer.OrdinalIgnoreCase)) continue;
            slots.Add(int.Parse(RunName().Match(Path.GetFileName(path)).Groups[1].Value));
            var (wasOn, isOn) = (run.Mods.Except(now, StringComparer.OrdinalIgnoreCase).ToList(), now.Except(run.Mods, StringComparer.OrdinalIgnoreCase).ToList());
            off.AddRange(wasOn); on.AddRange(isOn);
            reordered |= wasOn.Count + isOn.Count == 0;
        }
        // Runs of another account are kept, because that account may be chosen again.
        foreach (var (path, run) in known) if (!next.ContainsKey(path) && File.Exists(path)) next[path] = run;
        if (next.Count != known.Count || next.Any(n => !known.TryGetValue(n.Key, out var old) || old.Hash != n.Value.Hash)) JsonFile.Save(file, next);
        return slots.Count == 0 ? null : new RunChanges([.. slots], [.. off.Distinct(StringComparer.OrdinalIgnoreCase)], [.. on.Distinct(StringComparer.OrdinalIgnoreCase)], reordered);
    }
}
