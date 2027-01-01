using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public class GameLocatorTests
{
    const string Vdf = """
        "libraryfolders"
        {
            "0" { "path"  "C:\\Steam" }
            "1" { "path"  "E:\\SteamLibrary" }
        }
        """;

    [Fact]
    public void ParseLibraries_reads_every_path() =>
        Assert.Equal([@"C:\Steam", @"E:\SteamLibrary"], GameLocator.ParseLibraries(Vdf));

    [Fact]
    public void Find_uses_library_that_has_manifest()
    {
        using var fake = new FakeGame();
        var steam = Path.Combine(fake.Root, "MainSteam");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
            $"\"path\" \"{steam.Replace(@"\", @"\\")}\"\n\"path\" \"{fake.Paths.SteamDir!.Replace(@"\", @"\\")}\"");
        File.WriteAllText(Path.Combine(fake.Paths.SteamDir!, "steamapps", "appmanifest_250900.acf"), "");

        var found = GameLocator.Find(steam, Path.Combine(fake.Root, "Documents"));

        Assert.Equal(fake.Paths with { SteamDir = steam }, found);
    }

    [Fact]
    public void Find_returns_null_when_not_installed()
    {
        using var fake = new FakeGame();   // game folder exists, but Steam has no manifest for it
        Assert.Null(GameLocator.Find(fake.Paths.SteamDir, fake.Root));
        Assert.Null(GameLocator.Find(null, fake.Root));
    }

    [Fact]
    public void FromGameDir_rejects_folder_without_game()
    {
        using var fake = new FakeGame();
        Assert.Null(GameLocator.FromGameDir(fake.Root, null, fake.Root));
        Assert.NotNull(GameLocator.FromGameDir(fake.Paths.GameDir, null, fake.Root));
    }

    [Fact]
    public void FromGameDir_uses_the_game_when_its_Repentogon_folder_is_chosen()
    {
        using var game = new FakeGame();
        var inner = Directory.CreateDirectory(Path.Combine(game.Paths.GameDir, "Repentogon")).FullName;
        File.WriteAllText(Path.Combine(inner, "isaac-ng.exe"), "");
        Assert.Equal(game.Paths.GameDir, GameLocator.FromGameDir(inner, null, game.Root)!.GameDir);
        Assert.Equal(game.Paths.GameDir, GameLocator.FromGameDir(inner + "\\", null, game.Root)!.GameDir);
    }
}
