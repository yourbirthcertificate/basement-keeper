using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class CrashFinderTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    readonly Dictionary<string, string[]> needs = [];
    public void Dispose() => game.Dispose();
    CrashFinder Open() => new(Path.Combine(game.Root, "data"), new ModToggler(new WriteGuard(isaac)), (mod, all) => all.Where(m => needs.GetValueOrDefault(mod.Folder, []).Contains(m.Folder)));
    string[] On => [.. Directory.EnumerateDirectories(game.Paths.ModsDir).Where(d => !File.Exists(Path.Combine(d, "disable.it"))).Select(d => Path.GetFileName(d)).Order()];
    void Add(int count) { for (var i = 0; i < count; i++) game.AddMod($"m{i:00}"); }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(42)]
    public void Finds_every_possible_culprit_and_brings_the_setup_back(int count)
    {
        Add(count); game.AddMod("off", enabled: false);
        foreach (var culprit in On)
        {
            var before = On;
            var mods = game.Scan();   // which mods are on is read from disk at every switch
            Open().Start(mods);
            var rounds = 0;
            while (!Open().Hunt!.Found) { rounds++; Open().Answer(mods, broke: On.Contains(culprit)); }   // a new finder each time, as after a restart
            Assert.Equal(culprit, Open().Hunt!.Suspects.Single());
            Assert.InRange(rounds, 1, CrashFinder.Rounds(count));
            Assert.Equal(before.Except([culprit]), On);   // everything is back except the suspect
            Open().Stop(game.Scan(), putBack: true);
            Assert.Equal(before, On);
            Assert.Null(Open().Hunt);
        }
    }

    [Fact]
    public void Keeping_the_found_mod_off_restores_the_rest()
    {
        Add(2);
        var finder = Open(); finder.Start(game.Scan());
        finder.Answer(game.Scan(), broke: true);
        finder.Stop(game.Scan(), putBack: false);
        Assert.Equal(["m01"], On);
    }

    [Fact]
    public void Mods_that_need_each_other_are_tested_together()
    {
        Add(8); needs["m00"] = ["m07"]; needs["m07"] = ["m06"];
        var finder = Open(); finder.Start(game.Scan());
        for (; !finder.Hunt!.Found; finder.Answer(game.Scan(), broke: On.Contains("m07")))
            Assert.True(!On.Contains("m00") || On.Contains("m07") && On.Contains("m06"), string.Join(" ", On));
        Assert.Equal("m07", finder.Hunt.Suspects.Single());
    }

    [Fact]
    public void All_mods_needing_each_other_still_ends()
    {
        Add(3); needs["m00"] = ["m01"]; needs["m01"] = ["m02"]; needs["m02"] = ["m00"];
        var finder = Open(); finder.Start(game.Scan());
        for (var i = 0; i < 5 && !finder.Hunt!.Found; i++) finder.Answer(game.Scan(), broke: true);
        Assert.True(finder.Hunt!.Found);
    }

    [Fact]
    public void Never_breaking_is_reported_as_weak()
    {
        Add(4);
        var finder = Open(); finder.Start(game.Scan());
        while (!finder.Hunt!.Found) finder.Answer(game.Scan(), broke: false);
        Assert.Equal(0, finder.Hunt.Broke);
    }

    [Fact]
    public void A_refused_step_changes_nothing()
    {
        Add(4);
        var finder = Open();
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => finder.Start(game.Scan()));
        Assert.Null(Open().Hunt);
        isaac.Running = false;
        finder.Start(game.Scan());
        var (hunt, on) = (finder.Hunt, On);
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => finder.Answer(game.Scan(), true));
        Assert.Throws<GameRunningException>(() => finder.Stop(game.Scan(), true));
        Assert.Equal(hunt!.Round, Open().Hunt!.Round);
        Assert.Equal(on, On);
    }

    [Fact]
    public void Removed_mods_are_skipped_and_an_empty_hunt_ends()
    {
        Add(4);
        var finder = Open(); finder.Start(game.Scan());
        Directory.Delete(game.Mod("m00").FullPath, true); Directory.Delete(game.Mod("m01").FullPath, true);
        finder.Answer(game.Scan(), broke: true);   // only m00 and m01 were on
        Assert.Null(finder.Hunt);
        Assert.Equal(["m02", "m03"], On);
    }

    [Fact]
    public void One_mod_is_too_few()
    {
        Add(1);
        Assert.Throws<InvalidDataException>(() => Open().Start(game.Scan()));
    }
}
