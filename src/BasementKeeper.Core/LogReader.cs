using System.Globalization;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

/// <summary>Certain: the log names a file in the mod's folder. Likely: it gives only the mod's name.</summary>
public enum Sureness { Certain, Likely, Unknown }

public enum FailureKind { DidNotLoad, KeptFailing }

public sealed record Finding(Mod? Mod, string? ReportedName, FailureKind Kind, Sureness Sureness, int Count, string SampleLine)
{
    /// <summary>The same for every error of one mod.</summary>
    public string Key => Mod?.Folder ?? ReportedName ?? "";
}

public sealed record LogReport(DateTimeOffset? Started, string? GameVersion, bool Repentogon, IReadOnlyList<Finding> Findings);

public static partial class LogReader
{
    private const string LoadFailure = "There was an error running the lua file: ";

    [GeneratedRegex(@"Logging started at \[(.+?) GMT\]")]
    private static partial Regex StartTime();
    [GeneratedRegex(@"Binding of Isaac: Repentance\+ (v\S+)")]
    private static partial Regex Version();
    [GeneratedRegex(@"[\\/]Repentogon[\\/]isaac-ng\.exe", RegexOptions.IgnoreCase)]
    private static partial Regex RepentogonExe();
    [GeneratedRegex("Error in \"[^\"]*\" call from \"(.*?)\": (.*)")]
    private static partial Regex CallbackError();
    [GeneratedRegex(@"[\\/]mods[\\/]([^\\/]+)[\\/]", RegexOptions.IgnoreCase)]
    private static partial Regex ModFolder();

    /// <summary>Returns null if the game has not written a log yet.</summary>
    public static LogReport? Read(string logPath, IReadOnlyList<Mod> mods)
    {
        try
        {
            using var file = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            return Parse(reader, mods);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public static LogReport Parse(TextReader log, IReadOnlyList<Mod> mods)
    {
        DateTimeOffset? started = null;
        string? version = null, lastError = null;
        var repentogon = false;
        var found = new Dictionary<string, Finding>(StringComparer.OrdinalIgnoreCase);

        while (log.ReadLine() is { } line)
        {
            if (line.Contains("] - ERR: ")) { lastError = line; continue; }

            var at = line.IndexOf(LoadFailure, StringComparison.Ordinal);
            if (at >= 0)
            {
                var (mod, name, sure) = Blame(line[at..], null, mods);
                Add(found, new Finding(mod, name, FailureKind.DidNotLoad, sure, 1, lastError ?? line));
            }
            else if (CallbackError().Match(line) is { Success: true } error)
            {
                var (mod, name, sure) = Blame(error.Groups[2].Value, error.Groups[1].Value, mods);
                Add(found, new Finding(mod, name, FailureKind.KeptFailing, sure, 1, line));
            }
            else if (started is null && StartTime().Match(line) is { Success: true } time &&
                DateTimeOffset.TryParse(time.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)) started = when;
            else if (version is null && Version().Match(line) is { Success: true } v) version = v.Groups[1].Value;
            else if (!repentogon && line.StartsWith("[INFO] - \t") && RepentogonExe().IsMatch(line)) repentogon = true;
            lastError = null;
        }
        return new LogReport(started, version, repentogon, [.. found.Values.OrderBy(f => f.Kind).ThenByDescending(f => f.Count)]);
    }

    private static (Mod? Mod, string? Name, Sureness Sure) Blame(string text, string? reportedName, IReadOnlyList<Mod> mods)
    {
        if (ModFolder().Match(text) is { Success: true } path)
        {
            var folder = path.Groups[1].Value;
            return (mods.FirstOrDefault(m => m.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)), folder, Sureness.Certain);
        }
        var named = mods.Where(m => Same(m.Name) || Same(m.DisplayName)).ToList();
        return named.Count == 1 ? (named[0], reportedName, Sureness.Likely) : (null, reportedName, Sureness.Unknown);

        bool Same(string name) => name.Equals(reportedName, StringComparison.OrdinalIgnoreCase);
    }

    private static void Add(Dictionary<string, Finding> found, Finding next)
    {
        var key = next.Key;
        if (!found.TryGetValue(key, out var old)) { found[key] = next; return; }
        var main = next.Kind < old.Kind ? next : old;   // failing to load matters more than later errors
        found[key] = main with { Count = old.Count + 1, Sureness = old.Sureness < next.Sureness ? old.Sureness : next.Sureness };
    }
}
