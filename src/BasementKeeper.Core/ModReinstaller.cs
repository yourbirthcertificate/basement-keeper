namespace BasementKeeper.Core;

/// <summary>Replaces a mod's folder with the copy Steam keeps of it.</summary>
public sealed class ModReinstaller(string dataDir, WriteGuard guard)
{
    // Isaac makes these itself, so Steam's copy doesn't have them.
    private static readonly string[] OwnFiles = [ModScanner.DisableFile, "thumb.png"];

    private static string? CopyOf(GamePaths paths, Mod mod) => mod.WorkshopId is { Length: > 0 } id && id.All(char.IsAsciiDigit)
        ? Path.GetFullPath(Path.Combine(paths.GameDir, "..", "..", "workshop", "content", GameLocator.AppId, id)) : null;

    public static bool HasCopy(GamePaths paths, Mod mod) => CopyOf(paths, mod) is { } copy && File.Exists(Path.Combine(copy, "metadata.xml"));

    /// <summary>Returns what puts the old files back.</summary>
    public Action Reinstall(GamePaths paths, Mod mod)
    {
        guard.ThrowIfRunning();
        if (!HasCopy(paths, mod)) throw new IOException("Steam has no copy of this mod on this PC.");
        var old = Path.Combine(dataDir, "replaced-mods", mod.Folder);
        var saving = old + ".new";
        if (Directory.Exists(saving)) Directory.Delete(saving, true);
        Copy(mod.FullPath, saving);
        if (Directory.Exists(old)) Directory.Delete(old, true);   // only the last one of each mod is kept
        Directory.Move(saving, old);

        Replace(paths, mod, CopyOf(paths, mod)!, keep: OwnFiles);
        return () => { guard.ThrowIfRunning(); Replace(paths, mod, old, keep: []); };
    }

    /// <summary>The new folder is made complete beside the mods folder, then swapped in.</summary>
    private static void Replace(GamePaths paths, Mod mod, string source, string[] keep)
    {
        var id = Guid.NewGuid().ToString("N");
        var (next, last) = (Path.Combine(paths.GameDir, $"basement-keeper-new-{id}"), Path.Combine(paths.GameDir, $"basement-keeper-old-{id}"));
        try
        {
            Copy(source, next);
            foreach (var name in keep)
                if (File.Exists(Path.Combine(mod.FullPath, name)) && !File.Exists(Path.Combine(next, name))) File.Copy(Path.Combine(mod.FullPath, name), Path.Combine(next, name));
            Directory.Move(mod.FullPath, last);
            try { Directory.Move(next, mod.FullPath); }
            catch { Directory.Move(last, mod.FullPath); throw; }
        }
        finally { if (Directory.Exists(next)) Directory.Delete(next, true); }
        Directory.Delete(last, true);
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
    }
}
