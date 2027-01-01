using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public enum OptionOwner { Launcher, Game }

/// <param name="Warning">Has to be confirmed before it is switched on.</param>
public sealed record RepentogonOption(OptionOwner Owner, string Section, string Key, bool Default, string Title, string Text, string? Warning = null);

/// <param name="Version">Empty if it can't be told.</param>
/// <param name="Since">When these files were put there.</param>
public sealed record RepentogonInstall(string Version, DateTimeOffset Since);

/// <summary>Reads and changes the settings files of the official launcher and of REPENTOGON itself. Installing stays the launcher's job.</summary>
public sealed partial class Repentogon(string dataDir, IGameProcess isaac, IGameProcess launcher)
{
    public static IReadOnlyList<RepentogonOption> Options { get; } =
    [
        new(OptionOwner.Launcher, "Repentogon", "Update", true, "Keep REPENTOGON up to date", "The launcher looks for a new version each time it starts."),
        new(OptionOwner.Launcher, "Repentogon", "UnstableUpdates", false, "Get unfinished versions", "Installs test versions before they are released.",
            "Test versions crash more often, and mods may break. The REPENTOGON team doesn't recommend them for most players."),
        new(OptionOwner.Launcher, "General", "StealthMode", false, "Start Isaac when the launcher opens", "Only matters when you open the launcher yourself. Play in this app always starts Isaac straight away."),
        new(OptionOwner.Launcher, "Repentogon", "SkipUpdateMods", false, "Don't update mods before playing", "Starts faster, but mods stay at the version you have."),
        new(OptionOwner.Launcher, "Repentogon", "SkipWaitModDownloads", false, "Don't wait for mod downloads", "Isaac starts while Steam is still downloading mods, so those may be missing."),
        new(OptionOwner.Launcher, "Repentogon", "Console", false, "Show the developer console window", "A second window with messages for mod makers."),
        new(OptionOwner.Launcher, "Vanilla", "LuaDebug", false, "Give mods full access to this PC (luadebug)", "A few mods for mod makers ask for this. Leave it off otherwise.",
            "Every mod you have, and every update it gets, could then read, change or delete your files and steal logins."),

        new(OptionOwner.Game, "VanillaTweaks", "SkipIntro", false, "Skip the intro", "No more \"Isaac and his mother\" each time you start."),
        new(OptionOwner.Game, "VanillaTweaks", "QuickRoomClear", false, "Clear rooms faster", "Doors open and rewards appear sooner. Bosses still finish dying first."),
        new(OptionOwner.Game, "VanillaTweaks", "InterpolV2", false, "Smooth animations at 60 fps", "Draws in-between frames for animations."),
        new(OptionOwner.Game, "VanillaTweaks", "StatHUDPlanetarium", true, "Show the Planetarium chance", "Adds it to the stats on the left. Needs Planetariums to be unlocked."),
        new(OptionOwner.Game, "VanillaTweaks", "BetterVoidGeneration", false, "More rooms in The Void", "The Void uses rooms from every floor you have unlocked."),
        new(OptionOwner.Game, "VanillaTweaks", "HushLaserSpeedFix", true, "Fix Hush's laser speed", "Fixes a bug in the game that makes the lasers too fast."),
        new(OptionOwner.Game, "VanillaTweaks", "EcoMode", false, "Rest while minimised", "Uses less power. Mods that draw every frame may not like it."),
        new(OptionOwner.Game, "VanillaTweaks", "DisableExitPrompt", false, "Quit without asking", "Closes Isaac without the \"are you sure\" window."),
    ];

    [GeneratedRegex(@"Identified zhlRepentogon\.dll version (\S+)")]
    private static partial Regex LoggedVersion();
    [GeneratedRegex(@"^v(\d\S*)")]
    private static partial Regex ChangelogVersion();

    private static string FileOf(GamePaths paths, OptionOwner owner) => owner == OptionOwner.Launcher
        ? Path.Combine(Path.GetDirectoryName(paths.DocsDir)!, "repentogon_launcher.ini")
        : Path.Combine(paths.DocsDir, "Repentogon", "options.ini");

    public static bool HasFile(GamePaths paths, OptionOwner owner) => File.Exists(FileOf(paths, owner));

    /// <summary>Null if the settings file doesn't exist yet.</summary>
    public bool? Get(GamePaths paths, RepentogonOption option)
    {
        if (!HasFile(paths, option.Owner)) return null;
        return IniText.Get(FileOf(paths, option.Owner), option.Section, option.Key)?.ToLowerInvariant() switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" => false,
            _ => option.Default,
        };
    }

    /// <summary>Returns what puts the old value back.</summary>
    public Action Set(GamePaths paths, RepentogonOption option, bool on)
    {
        return Set(paths, option.Owner, option.Section, option.Key, on ? "1" : "0", option.Default ? "1" : "0");
    }

    /// <summary>How much memory all mods together may use, such as 1024M. Null if the settings file doesn't exist yet.</summary>
    public static string? LuaMemory(GamePaths paths) =>
        HasFile(paths, OptionOwner.Launcher) ? IniText.Get(FileOf(paths, OptionOwner.Launcher), "Vanilla", "LuaHeapSize") is { Length: > 0 } size ? size : DefaultLuaMemory : null;
    private const string DefaultLuaMemory = "1024M";
    public Action SetLuaMemory(GamePaths paths, string size) => Set(paths, OptionOwner.Launcher, "Vanilla", "LuaHeapSize", size, DefaultLuaMemory);

    private Action Set(GamePaths paths, OptionOwner owner, string section, string key, string wanted, string fallback)
    {
        var old = HasFile(paths, owner) ? IniText.Get(FileOf(paths, owner), section, key) : null;
        Write(wanted);
        return () => Write(old ?? fallback);

        void Write(string value)
        {
            var file = FileOf(paths, owner);
            // Both programs write all their settings when they close, which would undo this.
            if (owner == OptionOwner.Launcher && launcher.IsRunning()) throw new GameRunningException("Close the REPENTOGON launcher first. Nothing was changed.");
            if (owner == OptionOwner.Game && isaac.IsRunning()) throw new GameRunningException();
            if (!File.Exists(file)) throw new IOException("These settings don't exist yet. Start Isaac with REPENTOGON once first.");
            var original = Path.Combine(dataDir, "originals", owner == OptionOwner.Launcher ? "repentogon_launcher.ini" : "repentogon_options.ini");
            if (!File.Exists(original)) SafeFile.WriteAllBytes(original, File.ReadAllBytes(file));
            IniText.Set(file, section, key, value);
        }
    }

    /// <summary>Null if REPENTOGON isn't in the game folder.</summary>
    public static RepentogonInstall? Installed(GamePaths paths, string? launcherPath)
    {
        var dir = Path.Combine(paths.GameDir, "Repentogon");
        var exe = Path.Combine(dir, "isaac-ng.exe");
        if (!File.Exists(exe)) return null;
        var dll = Path.Combine(dir, "zhlREPENTOGON.dll");
        var file = File.Exists(dll) ? dll : exe;
        var (made, written) = (File.GetCreationTimeUtc(file), File.GetLastWriteTimeUtc(file));
        var version = (launcherPath is null ? null : Last(Path.Combine(Path.GetDirectoryName(launcherPath)!, "launcher.log"), LoggedVersion()))
            ?? Last(Path.Combine(dir, "rgon_changelog.txt"), ChangelogVersion(), lines: 5) ?? "";
        return new RepentogonInstall(version, made > written ? made : written);
    }

    private static string? Last(string path, Regex wanted, int lines = int.MaxValue)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            string? found = null;
            while (lines-- > 0 && reader.ReadLine() is { } line) if (wanted.Match(line) is { Success: true } match) found = match.Groups[1].Value;
            return found;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}
