using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

/// <param name="HasMainSaves">False if it holds only REPENTOGON's extra data.</param>
/// <param name="Manual">Never deleted by itself.</param>
/// <param name="HasRun">Has an unfinished run of Repentance+ in it.</param>
/// <param name="BeforeRestore">Made by a restore, of what it replaced.</param>
public sealed record SaveBackup(string Path, DateTimeOffset When, bool Manual, int FileCount, bool HasMainSaves, bool HasRun = false, bool BeforeRestore = false);

public sealed partial class SaveBackups(string dataDir, WriteGuard guard, TimeProvider clock)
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
    public SaveBackup? Create(GamePaths paths, string? accountId, bool manual) => Create(paths, accountId, manual ? "manual" : "auto");

    private SaveBackup? Create(GamePaths paths, string? accountId, string kind)
    {
        guard.ThrowIfRunning();   // the game may be halfway through writing a save
        var sources = Sources(paths, accountId).ToList();
        if (sources.Count == 0) return null;

        Directory.CreateDirectory(Folder);
        var target = FreeName(clock.GetUtcNow(), kind);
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

    [GeneratedRegex(@"^(cloud|documents)/rep\+gamestate\d\.dat$", RegexOptions.IgnoreCase)]
    private static partial Regex MainRun();
    /// <summary>REPENTOGON keeps more about a run in files of its own, and Isaac deletes those together with the run.</summary>
    [GeneratedRegex(@"^(cloud|documents)/rep\+gamestate\d\.dat$|^repentogon/.*gamestate\d\.\w+$", RegexOptions.IgnoreCase)]
    private static partial Regex RunFile();

    /// <summary>Puts saves back, after copying what is there now. Returns that copy, or null if there was nothing.</summary>
    /// <param name="onlyRun">Leaves progress and options alone.</param>
    public SaveBackup? Restore(GamePaths paths, string? accountId, SaveBackup backup, bool onlyRun)
    {
        guard.ThrowIfRunning();
        Verify(backup.Path);
        if (onlyRun && !backup.HasRun) throw new InvalidDataException("This backup has no unfinished run in it.");

        // All read before the copy is made, so nothing can get in between.
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        using (var zip = ZipFile.OpenRead(backup.Path))
        {
            List<SavedFile> list;
            using (var stream = zip.GetEntry(ManifestName)!.Open()) list = JsonSerializer.Deserialize<List<SavedFile>>(stream, JsonFile.Options) ?? [];
            foreach (var file in list.Where(f => !onlyRun || RunFile().IsMatch(f.Entry)))
            {
                if (file.Entry.StartsWith("cloud/", StringComparison.Ordinal) && !file.Source.Replace('\\', '/').Contains($"/userdata/{accountId}/", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("This backup is from another Steam account.");
                using var copy = zip.GetEntry(file.Entry)!.Open();
                using var bytes = new MemoryStream();
                copy.CopyTo(bytes);
                files[TargetOf(paths, accountId, file.Entry)] = bytes.ToArray();
            }
        }

        var before = Create(paths, accountId, "restore");
        // Parts of another run would not fit the restored saves.
        var extra = Sources(paths, accountId).Where(s => RunFile().IsMatch(s.Entry) && !files.ContainsKey(Path.GetFullPath(s.Source))).Select(s => Path.GetFullPath(s.Source)).ToList();
        var undo = new Stack<Action>();
        try
        {
            foreach (var target in files.Keys.Concat(extra))
            {
                var old = File.Exists(target) ? File.ReadAllBytes(target) : null;
                undo.Push(() => { if (old is null) File.Delete(target); else SafeFile.WriteAllBytes(target, old); });
                if (files.TryGetValue(target, out var bytes)) { if (old is null || !old.AsSpan().SequenceEqual(bytes)) SafeFile.WriteAllBytes(target, bytes); }
                else File.Delete(target);
            }
        }
        catch
        {
            foreach (var step in undo) try { step(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
        return before;
    }

    private static string TargetOf(GamePaths paths, string? accountId, string entry)
    {
        var slash = entry.IndexOf('/');
        var root = Path.GetFullPath(entry[..Math.Max(slash, 0)] switch
        {
            "cloud" when accountId is not null => CloudDir(paths, accountId),
            "repentogon" => Path.Combine(paths.DocsDir, "Repentogon"),
            "documents" => paths.DocsDir,
            _ => throw new InvalidDataException("This backup has files that don't belong in it."),
        });
        var target = Path.GetFullPath(Path.Combine(root, entry[(slash + 1)..]));
        return target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? target : throw new InvalidDataException("This backup has files that don't belong in it.");
    }

    private static IEnumerable<(string Entry, string Source)> Sources(GamePaths paths, string? accountId) =>
        FilesIn(accountId is null ? null : CloudDir(paths, accountId), "cloud")
            .Concat(FilesIn(Path.Combine(paths.DocsDir, "Repentogon"), "repentogon"))
            .Concat(FilesIn(paths.DocsDir, "documents", "*.dat", SearchOption.TopDirectoryOnly));   // used when Steam Cloud is off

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

    internal static string CloudDir(GamePaths paths, string accountId) =>
        Path.Combine(paths.SteamDir ?? "", "userdata", accountId, GameLocator.AppId, "remote");

    private static IEnumerable<(string Entry, string Source)> FilesIn(string? dir, string prefix, string pattern = "*",
        SearchOption depth = SearchOption.AllDirectories) =>
        Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, pattern, depth)
                .Select(f => ($"{prefix}/{Path.GetRelativePath(dir, f).Replace('\\', '/')}", f))
            : [];

    private string FreeName(DateTimeOffset when, string kind)
    {
        while (true)
        {
            var path = Path.Combine(Folder, $"{when.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}-{kind}.zip");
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
            return new SaveBackup(path, when, name[(split + 1)..] != "auto", zip.Entries.Count - 1,
                zip.Entries.Any(e => e.Name.Contains("persistentgamedata", StringComparison.OrdinalIgnoreCase)),
                zip.Entries.Any(e => MainRun().IsMatch(e.FullName)), name[(split + 1)..] == "restore");
        }
        catch (Exception e) when (e is InvalidDataException or IOException) { return null; }
    }
}
