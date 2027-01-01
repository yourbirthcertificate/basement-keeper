using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace BasementKeeper.Core;

/// <param name="HasMainSaves">False if it holds only REPENTOGON's extra data.</param>
public sealed record SaveBackup(string Path, DateTimeOffset When, bool Manual, int FileCount, bool HasMainSaves);

public sealed class SaveBackups(string dataDir, WriteGuard guard, TimeProvider clock)
{
    public int AutomaticToKeep { get; set; } = 20;
    private const string TimeFormat = "yyyyMMdd-HHmmss-fff";
    private const string ManifestName = "manifest.json";
    private sealed record SavedFile(string Entry, string Source, string Sha256);

    public string Folder { get; } = Path.Combine(dataDir, "save-backups");

    /// <summary>Steam accounts on this PC that have Isaac saves.</summary>
    public IReadOnlyList<string> FindAccounts(GamePaths paths)
    {
        var userdata = paths.SteamDir is null ? null : Path.Combine(paths.SteamDir, "userdata");
        return Directory.Exists(userdata)
            ? [.. Directory.EnumerateDirectories(userdata).Select(d => Path.GetFileName(d)).Where(id => Directory.Exists(CloudDir(paths, id))).Order()]
            : [];
    }

    /// <summary>Returns null if there are no saves to back up.</summary>
    public SaveBackup? Create(GamePaths paths, string? accountId, bool manual)
    {
        guard.ThrowIfRunning();   // the game may be halfway through writing a save
        var sources = FilesIn(accountId is null ? null : CloudDir(paths, accountId), "cloud")
            .Concat(FilesIn(Path.Combine(paths.DocsDir, "Repentogon"), "repentogon"))
            .Concat(FilesIn(paths.DocsDir, "documents", "*.dat", SearchOption.TopDirectoryOnly)).ToList();   // used when Steam Cloud is off
        if (sources.Count == 0) return null;

        Directory.CreateDirectory(Folder);
        var target = FreeName(clock.GetUtcNow(), manual);
        var temp = target + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                var manifest = new List<SavedFile>();
                foreach (var (entry, source) in sources)
                {
                    var bytes = File.ReadAllBytes(source);
                    using (var stream = zip.CreateEntry(entry).Open()) stream.Write(bytes);
                    manifest.Add(new SavedFile(entry, source, Convert.ToHexString(SHA256.HashData(bytes))));
                }
                using var list = zip.CreateEntry(ManifestName).Open();
                JsonSerializer.Serialize(list, manifest, JsonFile.Options);
            }
            Verify(temp);
            File.Move(temp, target);
        }
        finally { File.Delete(temp); }

        foreach (var old in All().Where(b => !b.Manual).Skip(AutomaticToKeep)) File.Delete(old.Path);
        return Read(target);
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<SaveBackup> All() =>
        Directory.Exists(Folder)
            ? [.. Directory.EnumerateFiles(Folder, "*.zip").Select(Read).OfType<SaveBackup>().OrderByDescending(b => b.When)]
            : [];

    /// <summary>Throws if any file in the backup differs from what was saved.</summary>
    public static void Verify(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var list = (zip.GetEntry(ManifestName) ?? throw new InvalidDataException("The backup has no file list.")).Open();
        foreach (var file in JsonSerializer.Deserialize<List<SavedFile>>(list, JsonFile.Options) ?? [])
        {
            using var copy = zip.GetEntry(file.Entry)?.Open();
            if (copy is null || Convert.ToHexString(SHA256.HashData(copy)) != file.Sha256)
                throw new InvalidDataException($"{file.Entry} was not backed up correctly.");
        }
    }

    private static string CloudDir(GamePaths paths, string accountId) =>
        Path.Combine(paths.SteamDir ?? "", "userdata", accountId, GameLocator.AppId, "remote");

    private static IEnumerable<(string Entry, string Source)> FilesIn(string? dir, string prefix, string pattern = "*",
        SearchOption depth = SearchOption.AllDirectories) =>
        Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, pattern, depth)
                .Select(f => ($"{prefix}/{Path.GetRelativePath(dir, f).Replace('\\', '/')}", f))
            : [];

    private string FreeName(DateTimeOffset when, bool manual)
    {
        while (true)
        {
            var path = Path.Combine(Folder, $"{when.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}-{(manual ? "manual" : "auto")}.zip");
            if (!File.Exists(path)) return path;
            when = when.AddMilliseconds(1);
        }
    }

    private static SaveBackup? Read(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var split = name.LastIndexOf('-');
        if (split < 0 || !DateTimeOffset.TryParseExact(name[..split], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)) return null;
        try
        {
            using var zip = ZipFile.OpenRead(path);
            return new SaveBackup(path, when, name[(split + 1)..] == "manual", zip.Entries.Count - 1,
                zip.Entries.Any(e => e.Name.Contains("persistentgamedata", StringComparison.OrdinalIgnoreCase)));
        }
        catch (Exception e) when (e is InvalidDataException or IOException) { return null; }
    }
}
