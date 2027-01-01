using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class SavedRunsTests : IDisposable
{
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();
    SavedRuns Runs => new(Path.Combine(game.Root, "data"));   // always from disk
    string Cloud => Path.Combine(game.Paths.SteamDir!, "userdata", "11", "250900", "remote");
    void Save(string file, string text) { Directory.CreateDirectory(Cloud); File.WriteAllText(Path.Combine(Cloud, file), text); }
    RunChanges? Check() => Runs.Check(game.Paths, "11", ModScanner.Scan(game.Paths.ModsDir));
    string Off(string mod) => Path.Combine(game.Paths.ModsDir, mod, "disable.it");

    [Fact]
    public void Without_a_saved_run_nothing_can_break()
    {
        game.AddMod("a"); Save("rep+persistentgamedata1.dat", "x"); Save("rep_gamestate1.dat", "older game");
        Assert.Null(Check());
        File.WriteAllText(Off("a"), "");
        Assert.Null(Check());
    }

    [Fact]
    public void Switched_mods_are_listed_until_they_are_back()
    {
        game.AddMod("a"); game.AddMod("b"); game.AddMod("c", enabled: false); Save("rep+gamestate2.dat", "run");
        Assert.Null(Check());
        File.WriteAllText(Off("a"), ""); File.Delete(Off("c"));
        var changes = Check()!;
        Assert.Equal([2], changes.Slots);
        Assert.Equal((["a"], ["c"], false), (changes.NowOff, changes.NowOn, changes.Reordered), new Same());
        File.Delete(Off("a")); File.WriteAllText(Off("c"), "");
        Assert.Null(Check());
    }

    sealed class Same : IEqualityComparer<(IReadOnlyList<string>, IReadOnlyList<string>, bool)>
    {
        public bool Equals((IReadOnlyList<string>, IReadOnlyList<string>, bool) x, (IReadOnlyList<string>, IReadOnlyList<string>, bool) y) =>
            x.Item1.SequenceEqual(y.Item1) && x.Item2.SequenceEqual(y.Item2) && x.Item3 == y.Item3;
        public int GetHashCode((IReadOnlyList<string>, IReadOnlyList<string>, bool) o) => 0;
    }

    [Fact]
    public void Another_load_order_counts_too()
    {
        game.AddMod("a", "A"); game.AddMod("b", "B"); Save("rep+gamestate1.dat", "run");
        Assert.Null(Check());
        game.AddMod("a", "Z");
        var changes = Check()!;
        Assert.True(changes.Reordered); Assert.Empty(changes.NowOff); Assert.Empty(changes.NowOn);
    }

    [Fact]
    public void A_run_saved_again_belongs_to_the_mods_of_now()
    {
        game.AddMod("a"); Save("rep+gamestate1.dat", "run"); Check();
        File.WriteAllText(Off("a"), ""); Assert.NotNull(Check());
        Save("rep+gamestate1.dat", "later");
        Assert.Null(Check());
        File.Delete(Path.Combine(Cloud, "rep+gamestate1.dat")); File.Delete(Off("a"));
        Assert.Null(Check());
    }
}
