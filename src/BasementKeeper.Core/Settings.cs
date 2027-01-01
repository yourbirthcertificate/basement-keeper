namespace BasementKeeper.Core;

public enum LaunchMode { Repentogon, Vanilla }

public sealed record Settings(string? GameDir = null, string? LauncherPath = null, LaunchMode Mode = LaunchMode.Repentogon,
    string? LastProfile = null, string? SteamAccountId = null,
    bool BackUpOnPlay = true, int BackupsToKeep = 20, bool CheckForUpdates = true);

public sealed class SettingsStore(string dataDir)
{
    private readonly string file = Path.Combine(dataDir, "settings.json");
    public Settings Load() => JsonFile.Load(file, new Settings());
    public void Save(Settings settings) => JsonFile.Save(file, settings);
}
