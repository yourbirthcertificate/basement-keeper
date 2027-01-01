using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public class LauncherLogTests
{
    static LaunchProgress Read(params string[] lines) => LauncherLog.Parse(string.Join("\r\n", lines.Select(l => $"[INFO] [2027-01-01 16:48:50] {l}")) + "\r\n");

    [Fact]
    public void Steps_follow_the_log()
    {
        List<string> log = ["Launcher started, version v0.5.1-beta"];
        LaunchStep Next(string line) { log.Add(line); return Read([.. log]).Step; }
        Assert.Equal(LaunchStep.Opening, Read([.. log]).Step);
        Assert.Equal(LaunchStep.Checking, Next("Updating Repentogon due to auto-updates"));
        Assert.Equal(LaunchStep.Installing, Next("RepentogonInstaller::DownloadRepentogon: Downloading REPENTOGON zip from `https://x`..."));
        Assert.Equal(LaunchStep.Installed, Next("RepentogonInstaller::InstallRepentogonThread: successfully installed Repentogon"));
        Assert.Equal(LaunchStep.Mods, Next("[MODUPDATER] Found 80 subscribed items."));
        Assert.Equal(LaunchStep.Mods, Next("[MODUPDATER] DONE: Updated Stats+ to version 2.1.3"));
        Assert.Equal(LaunchStep.Starting, Next("Starting injector"));
        Assert.Equal(LaunchStep.Running, Next("Waiting for isaac-ng.exe main thread to return"));
        Assert.Equal(LaunchStep.Closed, Next("isaac-ng.exe exited with exit code 0"));
        var all = Read([.. log]);
        Assert.Equal(["Stats+"], all.UpdatedMods);
        Assert.Equal(("v0.5.1-beta", 0L, null), (all.LauncherVersion, all.ExitCode, all.Problem));
    }

    [Fact]
    public void Problems_are_told_in_the_launchers_words()
    {
        var text = "[INFO] [2027-01-01 16:48:50] Launcher started, version v1\n[ERROR] [2027-01-01 16:48:51] Failed to launch game: The Isaac executable is not compatible with REPENTOGON! (3)\n";
        Assert.Equal((LaunchStep.Failed, "The Isaac executable is not compatible with REPENTOGON!"), (LauncherLog.Parse(text).Step, LauncherLog.Parse(text).Problem));
        Assert.Equal(LaunchStep.Failed, LauncherLog.Parse("[FATAL] [2027-01-01 16:48:51] No valid Isaac installation found\n").Step);
        Assert.Equal(LaunchStep.Failed, LauncherLog.Parse("[ERROR] [2027-01-01 16:48:51] Failed to create process: 5\n").Step);
        Assert.Equal(LaunchStep.Failed, LauncherLog.Parse("[ERROR] [x] RepentogonInstaller::InstallRepentogonThread: download failed\n").Step);
        Assert.NotEqual(LaunchStep.Failed, LauncherLog.Parse("[ERROR] [x] [MODUPDATER] ERROR copying Some mod\n").Step);   // the game still starts
    }

    [Fact]
    public void Only_the_newest_session_counts_because_the_launcher_adds_to_its_log()
    {
        var file = Path.GetTempFileName();
        var start = new DateTimeOffset(new DateTime(2027, 1, 1, 16, 48, 50, DateTimeKind.Local)).AddMilliseconds(400);
        const string old = "[INFO] [2027-01-01 13:47:30] Launcher started, version v0.5.1-beta\r\n[INFO] [2027-01-01 13:47:59] [MODUPDATER] DONE: Updated Old mod to version 2\r\n[INFO] [2027-01-01 13:50:14] isaac-ng.exe exited with exit code 0\r\n";
        try
        {
            File.WriteAllText(file, old);
            Assert.Null(LauncherLog.Read(file, start));
            File.AppendAllText(file, "[INFO] [2027-01-01 16:48:50] Launcher started, version v0.5.1-beta\r\n");
            using (File.Open(file, FileMode.Open, FileAccess.Write, FileShare.Read)) Assert.Equal(LaunchStep.Opening, LauncherLog.Read(file, start)!.Step);
            File.AppendAllText(file, "[INFO] [2027-01-01 16:49:39] Starting injector\r\n");
            var now = LauncherLog.Read(file, start)!;
            Assert.Equal(LaunchStep.Starting, now.Step); Assert.Empty(now.UpdatedMods);
            Assert.Null(LauncherLog.Read(file + "x", start));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Crash_codes_are_written_in_hex() =>
        Assert.Equal(0xcfffffff, Read("isaac-ng.exe exited with exit code 0xcfffffff").ExitCode);
}
