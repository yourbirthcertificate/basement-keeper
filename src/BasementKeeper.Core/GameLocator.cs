using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public sealed record GamePaths(string GameDir, string ModsDir, string DocsDir, string? SteamDir);

public static partial class GameLocator
{
    public const string AppId = "250900";

    [GeneratedRegex("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex LibraryPath();

    public static IReadOnlyList<string> ParseLibraries(string vdfText) =>
        [.. LibraryPath().Matches(vdfText).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"))];

    /// <summary>Looks through every Steam library for the one that has Isaac installed.</summary>
    public static GamePaths? Find(string? steamDir, string documentsDir)
    {
        if (steamDir is null) return null;
        var vdf = Path.Combine(steamDir, "steamapps", "libraryfolders.vdf");
        var libraries = File.Exists(vdf) ? ParseLibraries(File.ReadAllText(vdf)) : [];
        return libraries.Prepend(steamDir)
            .Where(lib => File.Exists(Path.Combine(lib, "steamapps", $"appmanifest_{AppId}.acf")))
            .Select(lib => FromGameDir(Path.Combine(lib, "steamapps", "common", "The Binding of Isaac Rebirth"), steamDir, documentsDir))
            .FirstOrDefault(paths => paths is not null);
    }

    public static GamePaths? FromGameDir(string gameDir, string? steamDir, string documentsDir) =>
        File.Exists(Path.Combine(gameDir, "isaac-ng.exe"))
            ? new GamePaths(gameDir, Path.Combine(gameDir, "mods"),
                Path.Combine(documentsDir, "My Games", "Binding of Isaac Repentance+"), steamDir)
            : null;
}
