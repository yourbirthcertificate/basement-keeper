using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class ModReinstallerTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    public void Dispose() => game.Dispose();
    ModReinstaller Open() => new(Path.Combine(game.Root, "data"), new WriteGuard(isaac));
    string SteamCopy(string id) => Path.Combine(game.Paths.GameDir, "..", "..", "workshop", "content", "250900", id);
    static string[] Files(string dir) => [.. Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => $"{Path.GetRelativePath(dir, f)}={File.ReadAllText(f)}").Order()];
    string[] Siblings => [.. Directory.EnumerateDirectories(game.Paths.GameDir).Select(d => Path.GetFileName(d)!)];

    string Broken()
    {
        var dir = game.AddMod("a_10", id: "10", enabled: false);
        File.WriteAllText(Path.Combine(dir, "main.lua"), "damaged"); File.WriteAllText(Path.Combine(dir, "thumb.png"), "picture"); File.WriteAllText(Path.Combine(dir, "left over.lua"), "old");
        Directory.CreateDirectory(Path.Combine(SteamCopy("10"), "resources"));
        File.Copy(Path.Combine(dir, "metadata.xml"), Path.Combine(SteamCopy("10"), "metadata.xml"));
        File.WriteAllText(Path.Combine(SteamCopy("10"), "main.lua"), "good"); File.WriteAllText(Path.Combine(SteamCopy("10"), "resources", "x.txt"), "x");
        return dir;
    }

    [Fact]
    public void Gets_Steams_files_and_keeps_the_switch_and_picture_and_undo_restores_all()
    {
        var dir = Broken();
        var before = Files(dir);
        var undo = Open().Reinstall(game.Paths, game.Mod("a_10"));
        Assert.Equal([.. Files(SteamCopy("10")).Append("disable.it=").Append("thumb.png=picture").Order()], Files(dir));
        Assert.Equal(["mods"], Siblings);
        undo();
        Assert.Equal(before, Files(dir));
        Assert.Equal(["mods"], Siblings);
    }

    [Fact]
    public void Only_possible_with_a_usable_copy_from_Steam()
    {
        game.AddMod("local"); game.AddMod("b_11", id: "11"); game.AddMod("odd", id: @"..\..");
        Broken();
        Assert.Equal(["a_10"], game.Scan().Where(m => ModReinstaller.HasCopy(game.Paths, m)).Select(m => m.Folder));
        Assert.Throws<IOException>(() => Open().Reinstall(game.Paths, game.Mod("b_11")));
    }

    [Fact]
    public void Refuses_while_Isaac_runs_and_survives_a_locked_file()
    {
        var dir = Broken();
        var before = Files(dir);
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => Open().Reinstall(game.Paths, game.Mod("a_10")));
        isaac.Running = false;
        using (File.Open(Path.Combine(dir, "main.lua"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => Open().Reinstall(game.Paths, game.Mod("a_10")));
        Assert.Equal(before, Files(dir));
        Assert.Equal(["mods"], Siblings);
    }
}
