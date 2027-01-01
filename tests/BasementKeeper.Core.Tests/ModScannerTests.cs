using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public class ModScannerTests
{
    [Fact]
    public void Scan_reads_name_id_version_tags()
    {
        using var game = new FakeGame();
        game.AddMod("stageapi_1", " Custom Stage API", "1348031964");
        var mod = Assert.Single(game.Scan());
        Assert.Equal(" Custom Stage API", mod.Name);
        Assert.Equal("Custom Stage API", mod.DisplayName);
        Assert.Equal("1348031964", mod.WorkshopId);
        Assert.Equal("1.2", mod.Version);
        Assert.Equal(["Lua", "Items"], mod.Tags);
        Assert.True(mod.Enabled);
        Assert.True(mod.HasLua);
        Assert.Null(mod.Problem);
    }

    [Fact]
    public void Scan_disable_it_means_off()
    {
        using var game = new FakeGame();
        game.AddMod("a", enabled: false);
        Assert.False(game.Mod("a").Enabled);
    }

    [Fact]
    public void Scan_keeps_mod_with_broken_xml()
    {
        using var game = new FakeGame();
        game.AddMod("bad", rawXml: "<metadata><name>Oops</metadata>");
        Assert.Equal("bad", game.Mod("bad").Name);
        Assert.NotNull(game.Mod("bad").Problem);
    }

    [Fact]
    public void Scan_keeps_mod_without_metadata()
    {
        using var game = new FakeGame();
        File.Delete(Path.Combine(game.AddMod("none"), "metadata.xml"));
        Assert.Equal("none", game.Mod("none").DisplayName);
        Assert.NotNull(game.Mod("none").Problem);
    }

    [Fact]
    public void Scan_sorts_by_DisplayName_ignoring_case()
    {
        using var game = new FakeGame();
        game.AddMod("1", "!!Zeta"); game.AddMod("2", "beta"); game.AddMod("3", "Alpha");
        Assert.Equal(["Alpha", "beta", "Zeta"], game.Scan().Select(m => m.DisplayName));
    }

    [Fact]
    public void Scan_finds_thumbnail()
    {
        using var game = new FakeGame();
        File.WriteAllText(Path.Combine(game.AddMod("a"), "MyThumb.PNG"), "");
        Assert.EndsWith("MyThumb.PNG", game.Mod("a").ThumbnailPath);
    }

    [Fact]
    public void Scan_missing_mods_folder_is_empty() => Assert.Empty(ModScanner.Scan(@"Z:\no\such\folder"));

    [Theory]
    [InlineData("!!~External item descriptions", "External item descriptions")]
    [InlineData(" Custom Stage API", "Custom Stage API")]
    [InlineData("'Enhanced Boss Bars", "Enhanced Boss Bars")]
    [InlineData("[RGON] Repentance Plus!", "Repentance Plus!")]
    [InlineData("[REP]Expansion Pack:The Glaze Ceremony", "Expansion Pack:The Glaze Ceremony")]
    [InlineData("Lazy MattPack [RGON]", "Lazy MattPack [RGON]")]
    [InlineData("!!!", "!!!")]
    public void CleanName(string name, string expected) => Assert.Equal(expected, ModScanner.CleanName(name));

    [Fact]
    public void Scan_survives_a_folder_it_cannot_open()
    {
        using var game = new FakeGame();
        game.AddMod("good");
        var gone = Directory.CreateDirectory(Path.Combine(game.Root, "gone")).FullName;
        var link = Path.Combine(game.Paths.ModsDir, "linked");
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", ["/c", "mklink", "/J", link, gone]) { CreateNoWindow = true, RedirectStandardOutput = true })!) mklink.WaitForExit();
        Directory.Delete(gone);
        var mods = game.Scan();
        Assert.Equal(["good", "linked"], mods.Select(m => m.Folder));
        Assert.NotNull(mods[1].Problem);
        Directory.CreateDirectory(gone);   // a broken link can't be deleted
        Directory.Delete(link);
    }
}
