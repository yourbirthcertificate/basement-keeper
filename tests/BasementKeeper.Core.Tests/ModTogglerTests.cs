using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class ModTogglerTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    readonly ModToggler toggler;
    public ModTogglerTests() => toggler = new ModToggler(new WriteGuard(isaac));
    public void Dispose() => game.Dispose();

    [Fact]
    public void Set_off_creates_empty_disable_it()
    {
        var dir = game.AddMod("a");
        toggler.Set(game.Mod("a"), false);
        Assert.Equal(0, new FileInfo(Path.Combine(dir, "disable.it")).Length);
        Assert.False(game.Mod("a").Enabled);
    }

    [Fact]
    public void Set_on_deletes_disable_it()
    {
        game.AddMod("a", enabled: false);
        toggler.Set(game.Mod("a"), true);
        Assert.True(game.Mod("a").Enabled);
    }

    [Fact]
    public void Set_same_state_changes_nothing()
    {
        var file = Path.Combine(game.AddMod("a", enabled: false), "disable.it");
        File.WriteAllText(file, "kept");
        toggler.Set(game.Mod("a"), false);
        Assert.Equal("kept", File.ReadAllText(file));
    }

    [Fact]
    public void Set_throws_and_writes_nothing_while_game_runs()
    {
        game.AddMod("a");
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => toggler.Set(game.Mod("a"), false));
        Assert.True(game.Mod("a").Enabled);
    }

    [Fact]
    public void SetMany_undoes_earlier_changes_when_one_fails()
    {
        game.AddMod("a"); game.AddMod("b", enabled: false); var gone = game.AddMod("c");
        var mods = game.Scan();
        Directory.Delete(gone, true);
        var changes = mods.Select(m => KeyValuePair.Create(m, m.Folder == "b")).ToList();
        Assert.ThrowsAny<IOException>(() => toggler.SetMany(changes.ToDictionary()));
        Assert.True(game.Mod("a").Enabled);
        Assert.False(game.Mod("b").Enabled);
    }

    [Fact]
    public void Undo_goes_on_when_one_step_fails()
    {
        using var game = new FakeGame();
        foreach (var f in new[] { "a", "b", "c" }) game.AddMod(f);
        game.AddMod("d", enabled: false);
        var mods = game.Scan().ToDictionary(m => m.Folder);
        // Fails at d, after making b's new file impossible to remove.
        using var locked = File.Open(Path.Combine(mods["d"].FullPath, "disable.it"), FileMode.Open, FileAccess.Read, FileShare.None);
        var process = new Calls(n => { if (n == 3) File.SetAttributes(Path.Combine(mods["b"].FullPath, "disable.it"), FileAttributes.ReadOnly); });
        Assert.ThrowsAny<Exception>(() => new ModToggler(new WriteGuard(process)).SetMany(new Dictionary<Mod, bool>
            { [mods["a"]] = false, [mods["b"]] = false, [mods["c"]] = false, [mods["d"]] = true }));
        File.SetAttributes(Path.Combine(mods["b"].FullPath, "disable.it"), FileAttributes.Normal);
        Assert.True(game.Mod("a").Enabled);
        Assert.True(game.Mod("c").Enabled);
    }

    sealed class Calls(Action<int> on) : IGameProcess
    {
        int n;
        public bool IsRunning() { on(++n); return false; }
    }
}

public sealed class SafeFileTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bk-safe-").FullName;
    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void Writes_and_creates_folder()
    {
        var file = Path.Combine(dir, "new", "x.txt");
        SafeFile.WriteAllText(file, "héllo 💀");
        Assert.Equal("héllo 💀", File.ReadAllText(file));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(file)!));
    }

    [Fact]
    public void Keeps_old_content_and_leaves_no_temp_file_when_replace_fails()
    {
        var file = Path.Combine(dir, "x.txt");
        File.WriteAllText(file, "old");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<Exception>(() => SafeFile.WriteAllText(file, "new"));
        Assert.Equal("old", File.ReadAllText(file));
        Assert.Single(Directory.GetFiles(dir));
    }
}
