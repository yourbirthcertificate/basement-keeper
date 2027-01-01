using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class LogReaderTests : IDisposable
{
    const string Mods = "C:/Games/The Binding of Isaac Rebirth/mods";
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();

    LogReport Parse(params string[] lines) => LogReader.Parse(new StringReader(string.Join('\n', lines)), game.Scan());
    static string Callback(string name, string where) => $"[INFO] - Lua Debug: Error in \"MC_POST_UPDATE\" call from \"{name}\": {where}: attempt to index a nil value";

    [Fact]
    public void Real_log_names_ipecac_and_pog()
    {
        game.AddMod("ipecac_1925867065", "IPECAC Community Mod"); game.AddMod("pogforgooditems_2490515687", "!POG for Good Items");
        game.AddMod("epiphany_3012430463", "[Rep] The Binding of Isaac: Epiphany");
        var report = LogReader.Read(Path.Combine(AppContext.BaseDirectory, "Fixtures", "log-2027-01-01.txt"), game.Scan())!;

        Assert.Collection(report.Findings,
            f => Assert.Equal(("ipecac_1925867065", FailureKind.DidNotLoad, Sureness.Certain, 1), (f.Mod!.Folder, f.Kind, f.Sureness, f.Count)),
            f => Assert.Equal(("pogforgooditems_2490515687", FailureKind.KeptFailing, Sureness.Certain, 30), (f.Mod!.Folder, f.Kind, f.Sureness, f.Count)));
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 12, 48, 1, TimeSpan.Zero), report.Started);
        Assert.Equal("v1.9.7.12.J273", report.GameVersion);
        Assert.True(report.Repentogon);
    }

    [Fact]
    public void Vanilla_command_line_is_not_repentogon() =>
        Assert.False(Parse("[INFO] - Command Line: ", @"[INFO] - 	C:\Games\The Binding of Isaac Rebirth\isaac-ng.exe").Repentogon);

    [Fact]
    public void Repeated_errors_become_one_finding_with_count()
    {
        game.AddMod("a_1");
        var line = Callback("A", $"{Mods}/a_1/main.lua:5");
        var f = Assert.Single(Parse(line, line, line).Findings);
        Assert.Equal((3, line), (f.Count, f.SampleLine));
    }

    [Fact]
    public void ERR_line_is_sample_for_the_load_failure()
    {
        game.AddMod("a_1");
        var err = $"[INFO] - ERR: {Mods}/a_1/lib.lua:12: assertion failed!";
        var f = Assert.Single(Parse(err, $"[INFO] - There was an error running the lua file: {Mods}/a_1/main.lua").Findings);
        Assert.Equal((FailureKind.DidNotLoad, err), (f.Kind, f.SampleLine));
    }

    [Fact]
    public void Load_failure_blames_the_mod_that_was_loading()
    {
        game.AddMod("a_1"); game.AddMod("lib_2");
        var f = Assert.Single(Parse($"[INFO] - ERR: {Mods}/lib_2/api.lua:1: boom", $"[INFO] - There was an error running the lua file: {Mods}/a_1/main.lua").Findings);
        Assert.Equal("a_1", f.Mod!.Folder);
    }

    [Fact]
    public void Mod_that_failed_to_load_and_kept_failing_is_listed_once()
    {
        game.AddMod("a_1");
        var f = Assert.Single(Parse(Callback("A", $"{Mods}/a_1/main.lua:5"), $"[INFO] - There was an error running the lua file: {Mods}/a_1/main.lua").Findings);
        Assert.Equal((FailureKind.DidNotLoad, 2), (f.Kind, f.Count));
    }

    [Fact]
    public void Name_without_path_is_Likely_when_one_mod_matches()
    {
        game.AddMod("a_1", "!!Some Mod");
        var f = Assert.Single(Parse(Callback("some mod", "resources/scripts/main.lua:5")).Findings);
        Assert.Equal((Sureness.Likely, "a_1"), (f.Sureness, f.Mod!.Folder));
    }

    [Fact]
    public void Name_without_path_is_Unknown_when_none_or_several_match()
    {
        game.AddMod("a_1", "Twin"); game.AddMod("b_2", "!Twin");
        Assert.All(Parse(Callback("Twin", "?"), Callback("Nobody", "?")).Findings, f => Assert.Equal((Sureness.Unknown, null), (f.Sureness, f.Mod)));
    }

    [Fact]
    public void Folder_that_is_no_longer_installed_keeps_its_name()
    {
        var f = Assert.Single(Parse(Callback("Gone", $"{Mods}/gone_9/main.lua:5")).Findings);
        Assert.Equal(("gone_9", null), (f.ReportedName, f.Mod));
    }

    [Fact]
    public void Folder_match_ignores_case_and_slash_direction()
    {
        game.AddMod("My Mod+_1");
        Assert.Equal("My Mod+_1", Assert.Single(Parse(Callback("x", @"c:\games\MODS\my mod+_1\main.lua:5")).Findings).Mod!.Folder);
    }

    [Fact]
    public void Missing_log_returns_null() => Assert.Null(LogReader.Read(Path.Combine(game.Root, "no.txt"), []));

    [Fact]
    public void Empty_log_returns_no_findings() => Assert.Equal((null, null, 0), (Parse().Started, Parse().GameVersion, Parse().Findings.Count));

    [Fact]
    public void Log_being_written_can_still_be_read()
    {
        game.AddMod("a_1");
        var path = Path.Combine(game.Root, "log.txt");
        using var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        writer.Write(Callback("A", $"{Mods}/a_1/main.lua:5"));
        Assert.Single(LogReader.Read(path, game.Scan())!.Findings);
    }
}
