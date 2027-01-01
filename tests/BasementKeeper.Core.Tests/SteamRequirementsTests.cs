using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class SteamRequirementsTests : IDisposable
{
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();
    SteamRequirements Open() => new(Path.Combine(game.Root, "data"), TimeProvider.System);

    [Fact]
    public void Answers_are_kept_and_later_answers_replace_only_their_own()
    {
        game.AddMod("a", id: "10"); game.AddMod("b", id: "11"); game.AddMod("local", id: "");
        var steam = Open();
        Assert.Null(steam.Of(game.Mod("a")));
        steam.Learn(new Dictionary<string, IReadOnlyList<RequiredItem>> { ["10"] = [new("99", "Lib")], ["11"] = [] });
        steam.Learn(new Dictionary<string, IReadOnlyList<RequiredItem>> { ["11"] = [new("98", "Other")] });
        Assert.Equal([new("99", "Lib")], Open().Of(game.Mod("a"))!);
        Assert.Equal([new("98", "Other")], Open().Of(game.Mod("b"))!);
        Assert.Null(Open().Of(game.Mod("local")));
    }
}
