using System.Text;
using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class RepentogonTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new(), launcher = new();
    public void Dispose() => game.Dispose();

    const string Ini = "[General]\r\nIsaacExecutable = C:\\Games\\L\u00e9o\\isaac-ng.exe\r\n; mine\r\n[Repentogon]\r\nConsole = 0\r\nUpdate=1\r\n[Vanilla]\r\nLuaDebug = 0\r\n";
    string LauncherIni => Path.Combine(Path.GetDirectoryName(game.Paths.DocsDir)!, "repentogon_launcher.ini");
    string GameIni => Path.Combine(game.Paths.DocsDir, "Repentogon", "options.ini");
    Repentogon Open() => new(Path.Combine(game.Root, "data"), isaac, launcher);
    static RepentogonOption Option(string key) => Repentogon.Options.Single(o => o.Key == key);

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void Changing_one_setting_leaves_every_other_byte_alone(string newline)
    {
        var before = Encoding.Latin1.GetBytes(Ini.Replace("\r\n", newline));
        File.WriteAllBytes(LauncherIni, before);
        var undo = Open().Set(game.Paths, Option("Update"), false);
        Assert.Equal(Encoding.Latin1.GetString(before).Replace("Update=1", "Update=0"), Encoding.Latin1.GetString(File.ReadAllBytes(LauncherIni)));
        Assert.False(Open().Get(game.Paths, Option("Update")));
        undo();
        Assert.Equal(before, File.ReadAllBytes(LauncherIni));
    }

    [Fact]
    public void Missing_keys_read_as_the_default_and_are_added_to_their_section()
    {
        File.WriteAllText(LauncherIni, Ini);
        Assert.False(Open().Get(game.Paths, Option("SkipUpdateMods")));
        Open().Set(game.Paths, Option("SkipUpdateMods"), true);
        Open().Set(game.Paths, Option("StealthMode"), true);
        Assert.True(Open().Get(game.Paths, Option("SkipUpdateMods")));
        Assert.Equal(Ini.Replace("Update=1\r\n", "Update=1\r\nSkipUpdateMods = 1\r\n").Replace("; mine\r\n", "; mine\r\nStealthMode = 1\r\n"), File.ReadAllText(LauncherIni));
    }

    [Fact]
    public void The_same_key_in_another_section_is_not_touched()
    {
        File.WriteAllText(LauncherIni, "[Other]\nUpdate = 1\n[Repentogon]\nUpdate = 1");
        Open().Set(game.Paths, Option("Update"), false);
        Assert.Equal("[Other]\nUpdate = 1\n[Repentogon]\nUpdate = 0", File.ReadAllText(LauncherIni));
        File.WriteAllText(LauncherIni, "[Other]\nx = 1");   // no such section yet
        Open().Set(game.Paths, Option("Update"), false);
        Assert.Equal("[Other]\nx = 1\n[Repentogon]\nUpdate = 0\n", File.ReadAllText(LauncherIni));
    }

    [Fact]
    public void Undo_keeps_what_changed_since()
    {
        File.WriteAllText(LauncherIni, Ini);
        var undo = Open().Set(game.Paths, Option("Update"), false);
        Open().Set(game.Paths, Option("Console"), true);
        undo();
        Assert.Equal(Ini.Replace("Console = 0", "Console = 1"), File.ReadAllText(LauncherIni));
    }

    [Fact]
    public void Writing_is_refused_while_the_program_that_owns_the_file_runs()
    {
        File.WriteAllText(LauncherIni, Ini);
        Directory.CreateDirectory(Path.GetDirectoryName(GameIni)!);
        File.WriteAllText(GameIni, "[VanillaTweaks]\nSkipIntro = 0\n");
        launcher.Running = true;   // it writes all its settings when it closes
        Assert.Contains("launcher", Assert.Throws<GameRunningException>(() => Open().Set(game.Paths, Option("Update"), false)).Message);
        Open().Set(game.Paths, Option("SkipIntro"), true);
        (launcher.Running, isaac.Running) = (false, true);
        Assert.Throws<GameRunningException>(() => Open().Set(game.Paths, Option("SkipIntro"), false));
        Assert.True(Open().Get(game.Paths, Option("SkipIntro")));
        Assert.Equal(Ini, File.ReadAllText(LauncherIni));
    }

    [Fact]
    public void Without_the_file_nothing_is_known_or_written()
    {
        Assert.Null(Open().Get(game.Paths, Option("Update")));
        Assert.Throws<IOException>(() => Open().Set(game.Paths, Option("Update"), false));
        Assert.False(File.Exists(LauncherIni));
    }

    [Fact]
    public void First_change_keeps_a_copy_of_the_original()
    {
        File.WriteAllText(LauncherIni, Ini);
        Open().Set(game.Paths, Option("Update"), false); Open().Set(game.Paths, Option("Console"), true);
        Assert.Equal(Ini, File.ReadAllText(Path.Combine(game.Root, "data", "originals", "repentogon_launcher.ini")));
    }

    [Fact]
    public void Installed_version_comes_from_the_launcher_log_then_the_changelog()
    {
        var exe = Path.Combine(game.Root, "L", "REPENTOGONLauncher.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        Assert.Null(Repentogon.Installed(game.Paths, exe));
        var dir = Directory.CreateDirectory(Path.Combine(game.Paths.GameDir, "Repentogon")).FullName;
        File.WriteAllText(Path.Combine(dir, "isaac-ng.exe"), "");
        Assert.Equal("", Repentogon.Installed(game.Paths, null)!.Version);
        File.WriteAllText(Path.Combine(dir, "rgon_changelog.txt"), "v1.9.9 -\nWelcome");
        Assert.Equal("1.9.9", Repentogon.Installed(game.Paths, exe)!.Version);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe)!, "launcher.log"), "[INFO] [2027-01-01 13:47:48] Identified zhlRepentogon.dll version 1.9.9\n[INFO] [2027-01-01 13:47:48] Identified zhlRepentogon.dll version 2.0.0\n");
        Assert.Equal("2.0.0", Repentogon.Installed(game.Paths, exe)!.Version);
    }
}
