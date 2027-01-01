using System.IO.Compression;
using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class SaveBackupsTests : IDisposable
{
    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    readonly Clock clock = new();
    readonly SaveBackups backups;
    public SaveBackupsTests() => backups = new SaveBackups(Path.Combine(game.Root, "data"), new WriteGuard(isaac), clock);
    public void Dispose() => game.Dispose();

    string AddSave(string account, string file, string text)
    {
        var path = Path.Combine(game.Paths.SteamDir!, "userdata", account, "250900", "remote", file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void FindAccounts_lists_each_steam_account()
    {
        AddSave("11", "a.dat", ""); AddSave("22", "a.dat", "");
        Directory.CreateDirectory(Path.Combine(game.Paths.SteamDir!, "userdata", "33", "440"));
        Assert.Equal(["11", "22"], backups.FindAccounts(game.Paths));
        Assert.Empty(backups.FindAccounts(game.Paths with { SteamDir = null }));
    }

    [Fact]
    public void Create_copies_cloud_and_repentogon_files_of_that_account_only()
    {
        AddSave("11", "rep+persistentgamedata1.dat", "mine"); AddSave("22", "rep+persistentgamedata1.dat", "theirs");
        var rgon = Path.Combine(game.Paths.DocsDir, "Repentogon", "BossManager", "x.json");
        Directory.CreateDirectory(Path.GetDirectoryName(rgon)!); File.WriteAllText(rgon, "{}");

        var made = backups.Create(game.Paths, "11", manual: true)!;

        Assert.Equal((2, true, clock.Now), (made.FileCount, made.Manual, made.When));
        using var zip = ZipFile.OpenRead(made.Path);
        Assert.Equal(["cloud/rep+persistentgamedata1.dat", "manifest.json", "repentogon/BossManager/x.json"],
            zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        using var text = new StreamReader(zip.GetEntry("cloud/rep+persistentgamedata1.dat")!.Open());
        Assert.Equal("mine", text.ReadToEnd());
        Assert.Equal(made, Assert.Single(backups.All()));
    }

    [Fact]
    public void Verify_rejects_a_changed_copy()
    {
        AddSave("11", "a.dat", "good");
        var made = backups.Create(game.Paths, "11", true)!;
        SaveBackups.Verify(made.Path);
        using (var zip = ZipFile.Open(made.Path, ZipArchiveMode.Update))
        {
            zip.GetEntry("cloud/a.dat")!.Delete();
            using var w = new StreamWriter(zip.CreateEntry("cloud/a.dat").Open());
            w.Write("evil");
        }
        Assert.Throws<InvalidDataException>(() => SaveBackups.Verify(made.Path));
    }

    [Fact]
    public void Create_with_no_saves_returns_null()
    {
        Assert.Null(backups.Create(game.Paths, null, true));
        Assert.Empty(backups.All());
    }

    [Fact]
    public void Keeps_newest_20_automatic_and_every_manual()
    {
        AddSave("11", "a.dat", "x");
        for (var i = 0; i < 24; i++)
        {
            clock.Now = clock.Now.AddMinutes(1);
            backups.Create(game.Paths, "11", manual: i < 3);
        }
        var all = backups.All();
        Assert.Equal(3, all.Count(b => b.Manual));
        Assert.Equal(20, all.Count(b => !b.Manual));
        Assert.Equal(clock.Now, all[0].When);
        Assert.True(all.Zip(all.Skip(1)).All(p => p.First.When > p.Second.When));
    }

    [Fact]
    public void Two_backups_at_the_same_moment_are_both_kept()
    {
        AddSave("11", "a.dat", "x");
        backups.Create(game.Paths, "11", true); backups.Create(game.Paths, "11", true);
        Assert.Equal(2, backups.All().Count);
    }

    [Fact]
    public void Create_never_changes_source_files()
    {
        var file = AddSave("11", "a.dat", "x");
        var before = File.GetLastWriteTimeUtc(file);
        backups.Create(game.Paths, "11", true);
        Assert.Equal(before, File.GetLastWriteTimeUtc(file));
        Assert.Equal("x", File.ReadAllText(file));
    }

    [Fact]
    public void Create_refuses_while_game_runs()
    {
        AddSave("11", "a.dat", "x");
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => backups.Create(game.Paths, "11", true));
        Assert.Empty(backups.All());
    }

    [Fact]
    public void Locked_save_fails_and_lists_nothing_new()
    {
        var file = AddSave("11", "a.dat", "x");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => backups.Create(game.Paths, "11", true));
        Assert.Empty(backups.All());
        Assert.Empty(Directory.GetFiles(game.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Create_includes_saves_kept_in_Documents()
    {
        File.WriteAllText(Path.Combine(game.Paths.DocsDir, "rep+persistentgamedata1.dat"), "local");
        File.WriteAllText(Path.Combine(game.Paths.DocsDir, "log.txt"), "not a save");
        var made = backups.Create(game.Paths, null, manual: true)!;
        using var zip = ZipFile.OpenRead(made.Path);
        Assert.Equal(["documents/rep+persistentgamedata1.dat", "manifest.json"], zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
    }

    string AddRepentogon(string file, string text)
    {
        var path = Path.Combine(game.Paths.DocsDir, "Repentogon", file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void Restoring_the_run_brings_back_all_its_files_and_nothing_else()
    {
        var run = AddSave("11", "rep+gamestate1.dat", "run"); var progress = AddSave("11", "rep+persistentgamedata1.dat", "old");
        var extra = AddRepentogon("BossManager/remote_gamestate1.json", "boss"); var options = AddRepentogon("options.ini", "old");
        var made = backups.Create(game.Paths, "11", true)!;
        Assert.True(made.HasRun);
        File.Delete(run); File.Delete(extra); File.WriteAllText(progress, "new"); File.WriteAllText(options, "new");
        var stray = AddRepentogon("ItemPoolManager/remote_gamestate1.json", "of another run");

        var before = backups.Restore(game.Paths, "11", made, onlyRun: true)!;

        Assert.Equal(("run", "boss", "new", "new"), (File.ReadAllText(run), File.ReadAllText(extra), File.ReadAllText(progress), File.ReadAllText(options)));
        Assert.False(File.Exists(stray));
        Assert.Equal((true, false), (before.BeforeRestore, before.HasRun));
        backups.Restore(game.Paths, "11", before, onlyRun: false);   // undo
        Assert.False(File.Exists(run)); Assert.True(File.Exists(stray));
    }

    [Fact]
    public void Restoring_everything_brings_back_progress_too()
    {
        var progress = AddSave("11", "rep+persistentgamedata1.dat", "old");
        var made = backups.Create(game.Paths, "11", true)!;
        File.WriteAllText(progress, "new"); var laterRun = AddSave("11", "rep+gamestate1.dat", "later");
        Assert.Throws<InvalidDataException>(() => backups.Restore(game.Paths, "11", made, onlyRun: true));   // it has none
        backups.Restore(game.Paths, "11", made, onlyRun: false);
        Assert.Equal("old", File.ReadAllText(progress));
        Assert.False(File.Exists(laterRun));   // it belongs to the newer progress, and is in the copy made first
    }

    [Fact]
    public void Restore_refuses_when_it_is_not_safe()
    {
        var file = AddSave("11", "rep+gamestate1.dat", "run");
        var made = backups.Create(game.Paths, "11", true)!;
        File.WriteAllText(file, "now"); AddSave("22", "rep+gamestate1.dat", "theirs");
        Assert.Contains("another Steam account", Assert.Throws<InvalidDataException>(() => backups.Restore(game.Paths, "22", made, false)).Message);
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => backups.Restore(game.Paths, "11", made, false));
        isaac.Running = false;
        using (var zip = ZipFile.Open(made.Path, ZipArchiveMode.Update)) { zip.GetEntry("cloud/rep+gamestate1.dat")!.Delete(); using var w = new StreamWriter(zip.CreateEntry("cloud/rep+gamestate1.dat").Open()); w.Write("bad"); }
        Assert.Throws<InvalidDataException>(() => backups.Restore(game.Paths, "11", made, false));
        Assert.Equal("now", File.ReadAllText(file));
    }

    [Fact]
    public void A_restore_that_fails_halfway_changes_nothing()
    {
        var a = AddSave("11", "a.dat", "old"); var b = AddSave("11", "b.dat", "old");
        var made = backups.Create(game.Paths, "11", true)!;
        File.WriteAllText(a, "new"); File.WriteAllText(b, "new");
        using (File.Open(b, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => backups.Restore(game.Paths, "11", made, false));
        Assert.Equal(("new", "new"), (File.ReadAllText(a), File.ReadAllText(b)));
    }
}
