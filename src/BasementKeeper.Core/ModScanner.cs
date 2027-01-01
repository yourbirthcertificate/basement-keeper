using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace BasementKeeper.Core;

/// <param name="Name">Exactly as in metadata.xml. Leading spaces and symbols matter, because Isaac sorts by it.</param>
/// <param name="Problem">Why the mod's own information could not be read, or null.</param>
public sealed record Mod(string Folder, string FullPath, string Name, string DisplayName,
    string? WorkshopId, string Version, string Description, IReadOnlyList<string> Tags,
    bool Enabled, bool HasLua, string? ThumbnailPath, string? Problem);

public static partial class ModScanner
{
    public const string DisableFile = "disable.it";

    [GeneratedRegex(@"^[\s!~']*(?:\[(?:REP|RGON|BETA|REP\(\+\))\]\s*)?", RegexOptions.IgnoreCase)]
    private static partial Regex SortingPrefix();

    [GeneratedRegex(@"(thumb|preview|icon).*\.(png|jpg|gif)$", RegexOptions.IgnoreCase)]
    private static partial Regex Thumbnail();

    public static string CleanName(string name)
    {
        var clean = SortingPrefix().Replace(name, "").Trim();
        return clean.Length > 0 ? clean : name;
    }

    public static IReadOnlyList<Mod> Scan(string modsDir) =>
        Directory.Exists(modsDir)
            ? [.. Directory.EnumerateDirectories(modsDir).Select(Read)
                .OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(m => m.Folder, StringComparer.Ordinal)]
            : [];

    private static Mod Read(string dir)
    {
        var folder = Path.GetFileName(dir);
        XElement? meta = null;
        string? problem = null;
        try
        {
            meta = XDocument.Load(Path.Combine(dir, "metadata.xml"), LoadOptions.PreserveWhitespace).Root;
        }
        catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException)
        {
            problem = e is FileNotFoundException ? "This mod has no metadata.xml." : "This mod's metadata.xml can't be read.";
        }

        string? thumbnail = null;
        try { thumbnail = Directory.EnumerateFiles(dir).Where(f => Thumbnail().IsMatch(Path.GetFileName(f))).Order().FirstOrDefault(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problem = "This mod's folder can't be opened."; }

        string? Text(string element) => meta?.Element(element)?.Value is { } v && !string.IsNullOrWhiteSpace(v) ? v : null;
        var name = Text("name") ?? folder;
        return new Mod(folder, dir, name, CleanName(name), Text("id")?.Trim(), Text("version")?.Trim() ?? "",
            Text("description")?.Trim() ?? "",
            [.. meta?.Elements("tag").Select(t => (string?)t.Attribute("id")).OfType<string>() ?? []],
            !File.Exists(Path.Combine(dir, DisableFile)), File.Exists(Path.Combine(dir, "main.lua")),
            thumbnail, problem);
    }
}
