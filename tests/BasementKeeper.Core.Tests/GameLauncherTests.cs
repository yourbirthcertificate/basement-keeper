using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class GameLauncherTests : IDisposable
{
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();

    [Fact]
    public void Vanilla_opens_steam_rungameid_250900()
    {
        var plan = GameLauncher.Plan(game.Paths, LaunchMode.Vanilla, null);
        Assert.Equal(("steam://rungameid/250900", null), (plan.FileName, plan.Problem));
        Assert.Empty(plan.Arguments);
    }

    [Fact]
    public void Repentogon_starts_launcher_with_game_path()
    {
        var launcher = Path.Combine(game.Root, "REPENTOGONLauncher.exe");
        File.WriteAllText(launcher, "");
        var plan = GameLauncher.Plan(game.Paths, LaunchMode.Repentogon, launcher);
        Assert.Equal((launcher, null), (plan.FileName, plan.Problem));
        string[] both = [$"--isaac={Path.Combine(game.Paths.GameDir, "isaac-ng.exe")}", "--launch-mode=repentogon"];
        Assert.Equal([.. both, "--stealth-mode", "--basement-renovator"], plan.Arguments);
        Assert.Equal([.. both, "--force-repentogon-update"], GameLauncher.Update(game.Paths, launcher).Arguments);   // must not start the game
    }

    [Theory]
    [InlineData(null)]
    [InlineData(@"Z:\moved\REPENTOGONLauncher.exe")]
    public void Repentogon_without_launcher_has_Problem(string? path) =>
        Assert.Equal("Choose where REPENTOGONLauncher.exe is.", GameLauncher.Plan(game.Paths, LaunchMode.Repentogon, path).Problem);

    [Fact]
    public void Start_refuses_when_game_is_already_running() =>
        Assert.Equal("Isaac is already running.", Assert.Throws<GameRunningException>(
            () => GameLauncher.Start(new LaunchPlan("must-not-start", [], null), new FakeProcess(true))).Message);

    [Fact]
    public void Start_refuses_a_plan_with_a_problem() =>
        Assert.Throws<InvalidOperationException>(() => GameLauncher.Start(new LaunchPlan("", [], "Choose"), new FakeProcess()));
}
