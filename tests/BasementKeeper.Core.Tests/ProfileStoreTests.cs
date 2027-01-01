using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    readonly string data;
    readonly ProfileStore store;
    public ProfileStoreTests()
    {
        data = Path.Combine(game.Root, "data");
        store = new ProfileStore(data, new ModToggler(new WriteGuard(isaac)));
    }
    public void Dispose() => game.Dispose();

    static Profile P(string name, params string[] on) => new(name, on, ["b", "a"], LaunchMode.Vanilla);

    [Theory]
    [InlineData("Main run")]
    [InlineData("Co-op / night 💀")]
    public void Save_then_All_returns_same_profile(string name)
    {
        store.Save(P(name, "a"));
        var back = Assert.Single(new ProfileStore(data, null!).All());
        Assert.Equal(name, back.Name);
        Assert.Equal(["a"], back.EnabledFolders);
        Assert.Equal(["b", "a"], back.Order);
        Assert.Equal(LaunchMode.Vanilla, back.Mode);
    }

    [Fact]
    public void Save_same_name_replaces_ignoring_case()
    {
        store.Save(P("Main", "a")); store.Save(P("MAIN", "b"));
        Assert.Equal(["b"], Assert.Single(store.All()).EnabledFolders);
    }

    [Fact]
    public void Save_refuses_blank_name() => Assert.Throws<ArgumentException>(() => store.Save(P("  ")));

    [Fact]
    public void Delete_removes_only_that_profile()
    {
        store.Save(P("One")); store.Save(P("Two"));
        store.Delete("one");
        Assert.Equal("Two", Assert.Single(store.All()).Name);
    }

    [Fact]
    public void Apply_turns_listed_on_and_others_off()
    {
        game.AddMod("a", enabled: false); game.AddMod("b"); game.AddMod("c");
        var result = store.Apply(P("x", "A", "c"), game.Scan());
        Assert.Equal((1, 1), (result.TurnedOn, result.TurnedOff));
        Assert.Equal(["a", "c"], game.Scan().Where(m => m.Enabled).Select(m => m.Folder));
    }

    [Fact]
    public void Apply_lists_missing_mods_and_applies_the_rest()
    {
        game.AddMod("a", enabled: false);
        Assert.Equal(["gone"], store.Apply(P("x", "a", "gone"), game.Scan()).Missing);
        Assert.True(game.Mod("a").Enabled);
    }

    [Fact]
    public void Apply_throws_while_game_runs_and_changes_nothing()
    {
        game.AddMod("a", enabled: false);
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => store.Apply(P("x", "a"), game.Scan()));
        Assert.False(game.Mod("a").Enabled);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    public void Damaged_profiles_are_kept_aside(string text)
    {
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "profiles.json"), text);
        Assert.Empty(store.All());
        Assert.Equal(text, File.ReadAllText(Assert.Single(Directory.GetFiles(data, "*.damaged"))));
    }

    [Fact]
    public void Settings_round_trip_and_survive_damage()
    {
        var settings = new SettingsStore(data);
        Assert.Equal(new Settings(), settings.Load());
        var mine = new Settings(@"C:\Game", @"C:\L.exe", LaunchMode.Vanilla, "Main", "42");
        settings.Save(mine);
        Assert.Equal(mine, settings.Load());
        File.WriteAllText(Path.Combine(data, "settings.json"), "oops");
        Assert.Equal(new Settings(), settings.Load());
        Assert.Single(Directory.GetFiles(data, "settings*.damaged"));
    }
}
