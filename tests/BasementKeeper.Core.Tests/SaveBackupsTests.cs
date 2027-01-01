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
}
