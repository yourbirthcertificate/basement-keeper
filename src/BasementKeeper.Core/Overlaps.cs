using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace BasementKeeper.Core;

/// <summary>Files of the game that two mods both replace, with different contents.</summary>
public sealed record Overlap(Mod A, Mod B, IReadOnlyList<string> Files);

/// <summary>Finds overlaps. Remembers what it read, so asking again is quick.</summary>
public sealed class OverlapFinder
{
    // Shared menu code and leftovers that many mods carry on purpose.
    private static readonly string[] Harmless = ["deadseascrolls/", "achievement display api/", "/placeholder.png"];
    private readonly ConcurrentDictionary<(string Path, string Version), Dictionary<string, string>> files = new();
    private readonly ConcurrentDictionary<(string Path, long Size, DateTime Changed), string> hashes = new();

    public IReadOnlyList<Overlap> Find(IEnumerable<Mod> mods)
    {
        var owners = new Dictionary<string, List<(Mod Mod, string Path)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in mods)
            foreach (var (name, path) in files.GetOrAdd((mod.FullPath, mod.Version), _ => FilesOf(mod)))
            {
                if (!owners.TryGetValue(name, out var list)) owners[name] = list = [];
                list.Add((mod, path));
            }

        var found = new Dictionary<(Mod, Mod), List<string>>();
        foreach (var (name, list) in owners.Where(o => o.Value.Count > 1).OrderBy(o => o.Key, StringComparer.Ordinal))
        {
            var hash = list.Select(f => Hash(f.Path)).ToList();
            for (var a = 0; a < list.Count; a++)
                for (var b = a + 1; b < list.Count; b++)
                {
                    if (hash[a] is null || hash[b] is null || hash[a] == hash[b]) continue;
                    var key = (list[a].Mod, list[b].Mod);
                    if (!found.TryGetValue(key, out var names)) found[key] = names = [];
                    names.Add(name);
                }
        }
        return [.. found.Select(f => new Overlap(f.Key.Item1, f.Key.Item2, f.Value))];
    }

    private static Dictionary<string, string> FilesOf(Mod mod)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var top in Directory.EnumerateDirectories(mod.FullPath, "resources*").Order())
                foreach (var path in Directory.EnumerateFiles(top, "*", SearchOption.AllDirectories))
                {
                    var name = Path.GetRelativePath(top, path).Replace('\\', '/');
                    if (!Harmless.Any(h => name.Contains(h, StringComparison.OrdinalIgnoreCase))) result[name] = path;
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // the scan already reports such a folder
        return result;
    }

    private string? Hash(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return hashes.GetOrAdd((path, info.Length, info.LastWriteTimeUtc), _ => { using var f = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)); });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}
