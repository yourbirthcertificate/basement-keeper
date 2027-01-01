using System.Globalization;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public enum LaunchStep { Opening, Checking, Installing, Installed, Mods, Starting, Running, Closed, Failed }

/// <param name="Problem">In the launcher's own words.</param>
public sealed record LaunchProgress(LaunchStep Step, string? LauncherVersion, IReadOnlyList<string> UpdatedMods, long? ExitCode, string? Problem);

/// <summary>Follows the official launcher through its launcher.log. It adds each session to the end of that file.</summary>
public static partial class LauncherLog
{
    [GeneratedRegex(@"^\[(?<level>\w+)\] \[[^\]]*\] (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Line();
    [GeneratedRegex(@"DONE: Updated (.+) to version ")]
    private static partial Regex Updated();
    [GeneratedRegex(@"exited with exit code (0x[0-9a-fA-F]+|-?\d+)")]
    private static partial Regex Exit();
    [GeneratedRegex(@"^Launcher started, version (\S+)")]
    private static partial Regex Started();
    [GeneratedRegex(@"^Failed to launch game: (.+?)(?: \(\d+\))?$")]
    private static partial Regex NotLaunched();

    [GeneratedRegex(@"^\[\w+\] \[(?<time>[^\]]+)\] Launcher started, ", RegexOptions.Multiline)]
    private static partial Regex Session();

    /// <summary>Null if the launcher hasn't started since then.</summary>
    public static LaunchProgress? Read(string path, DateTimeOffset since)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            var log = reader.ReadToEnd();
            if (Session().Matches(log).LastOrDefault() is not { } newest) return null;
            // The log has local time in whole seconds.
            var from = since.LocalDateTime;
            return DateTime.TryParseExact(newest.Groups["time"].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var began)
                && began >= from.AddTicks(-(from.Ticks % TimeSpan.TicksPerSecond)) ? Parse(log[newest.Index..]) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public static LaunchProgress Parse(string log)
    {
        var (step, mods) = (LaunchStep.Opening, new List<string>());
        string? version = null, problem = null;
        long? exit = null;
        foreach (Match line in Line().Matches(log))
        {
            var (level, text) = (line.Groups["level"].Value, line.Groups["text"].Value);
            if (Started().Match(text) is { Success: true } started) version = started.Groups[1].Value;
            if (Updated().Match(text) is { Success: true } updated) mods.Add(updated.Groups[1].Value.Trim());
            if (Exit().Match(text) is { Success: true } ended) exit = ended.Groups[1].Value is var code && code.StartsWith("0x", StringComparison.Ordinal)
                ? long.Parse(code[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : long.Parse(code, CultureInfo.InvariantCulture);

            var failed = NotLaunched().Match(text) is { Success: true } why ? why.Groups[1].Value
                : level == "FATAL" || (level == "ERROR" && (Has("Failed to create process") || Has("RemoteThread timed out") || Has("remote thread:") || Has("InstallRepentogonThread:"))) ? text[(text.LastIndexOf("::", StringComparison.Ordinal) is var i and >= 0 ? i + 2 : 0)..]
                : null;
            LaunchStep? next = failed is not null ? LaunchStep.Failed
                : Has("Updating Repentogon due") || Has("Installing Repentogon:") || Has("Forcibly updating Repentogon") ? LaunchStep.Checking
                : Has("Downloading REPENTOGON zip") ? LaunchStep.Installing
                : Has("successfully installed Repentogon") ? LaunchStep.Installed
                : text.StartsWith("[MODUPDATER]", StringComparison.Ordinal) ? LaunchStep.Mods
                : Has("Starting injector") ? LaunchStep.Starting
                : Has("Waiting for isaac-ng.exe main thread") ? LaunchStep.Running
                : Exit().IsMatch(text) ? LaunchStep.Closed : null;
            if (next is not { } reached) continue;
            (step, problem) = (reached, failed);   // a failed update doesn't stop the launcher from starting the version that is there
            bool Has(string part) => text.Contains(part, StringComparison.Ordinal);
        }
        return new LaunchProgress(step, version, mods, exit, problem);
    }
}
