using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;
using BasementKeeper.Core.Tests;

namespace BasementKeeper.App.Tests;

public sealed class FakeDialogs : IDialogs
{
    public string? Folder, File, Copied, Opened;
    public int Asked;
    public bool Fails;
    public Task<string?> PickFolder(string title) { Asked++; return Fails ? throw new TimeoutException() : Task.FromResult(Folder); }
    public Task<string?> PickProgram(string title) { Asked++; return Fails ? throw new TimeoutException() : Task.FromResult(File); }
    public Task CopyText(string text) { Copied = text; return Fails ? throw new TimeoutException() : Task.CompletedTask; }
    public void Open(string target) => Opened = target;
}

/// <summary>The whole app without a window, on a made-up game.</summary>
public sealed class AppUnderTest : IDisposable
{
    public FakeGame Game { get; } = new();
    public FakeProcess Isaac { get; } = new();
    public FakeDialogs Dialogs { get; } = new();
    public List<LaunchPlan> Started { get; } = [];
    public bool Installed = true;
    public string DataDir => Path.Combine(Game.Root, "data");

    public MainViewModel Open() => new(new AppServices(DataDir,
        chosen => Installed || chosen == Game.Paths.GameDir ? Game.Paths : null,
        Isaac, TimeProvider.System, Started.Add, Dialogs));

    public void WriteLog(string started, params string[] failingFolders) =>
        System.IO.File.WriteAllLines(Path.Combine(Game.Paths.DocsDir, "log.txt"),
            [$"[INFO] - Logging started at [{started} GMT] ", .. failingFolders.Select(f =>
                $"[INFO] - Lua Debug: Error in \"MC_POST_UPDATE\" call from \"{f}\": C:/Users/someone/Steam Games/mods/{f}/main.lua:5: boom")]);

    public void AddSave(string account)
    {
        var dir = Path.Combine(Game.Paths.SteamDir!, "userdata", account, "250900", "remote");
        Directory.CreateDirectory(dir);
        System.IO.File.WriteAllText(Path.Combine(dir, "rep+persistentgamedata1.dat"), account);
    }

    public void AddRepentogonData()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Game.Paths.DocsDir, "Repentogon")).FullName;
        System.IO.File.WriteAllText(Path.Combine(dir, "x.json"), "{}");
    }

    public void Dispose() => Game.Dispose();
}

public sealed class ModsViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    static string[] Names(MainViewModel vm) => [.. vm.ModsPage.Visible.Select(r => r.Name)];

    [Fact]
    public void Search_matches_name_and_tags()
    {
        app.Game.AddMod("a", "Apple"); app.Game.AddMod("b", "Berry");
        var vm = app.Open();
        vm.ModsPage.Query = " appl ";
        Assert.Equal(["Apple"], Names(vm));
        vm.ModsPage.Query = "items";
        Assert.Equal(2, vm.ModsPage.Visible.Count);
        vm.ModsPage.Query = "zzz";
        Assert.True(vm.ModsPage.NothingMatches);
        vm.ModsPage.ClearSearchCommand.Execute(null);
        Assert.Equal(2, vm.ModsPage.Visible.Count);
    }

    [Fact]
    public void Filters_show_on_off_and_broken()
    {
        app.Game.AddMod("a", "Apple"); app.Game.AddMod("b", "Berry", enabled: false); app.Game.AddMod("c", "Cherry");
        app.WriteLog("2027-01-01 12:00:00", "c", "b");
        var vm = app.Open();
        vm.ModsPage.Filter = ModFilter.On; Assert.Equal(["Apple", "Cherry"], Names(vm));
        vm.ModsPage.Filter = ModFilter.Off; Assert.Equal(["Berry"], Names(vm));
        vm.ModsPage.Filter = ModFilter.Broken; Assert.Equal(["Cherry"], Names(vm));   // already off: no longer a problem
        Assert.Equal(1, vm.ProblemCount);
    }

    [Fact]
    public void Toggle_updates_file_and_offers_undo()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.Equal("a is off", vm.Notice!.Text);
        vm.UndoCommand.Execute(null);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.True(vm.ModsPage.Visible[0].Enabled);
        Assert.Null(vm.Notice);
    }

    [Fact]
    public void Toggle_while_game_runs_keeps_state_and_shows_notice()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        app.Isaac.Running = true;
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.True(vm.ModsPage.Visible[0].Enabled);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.Equal("Close Isaac first. Nothing was changed.", vm.Notice!.Text);
        Assert.Null(vm.Notice.Undo);
    }

    [Fact]
    public void Toggle_of_deleted_mod_explains_and_removes_the_row()
    {
        var dir = app.Game.AddMod("a");
        var vm = app.Open();
        Directory.Delete(dir, true);
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.NotNull(vm.Notice);
        Assert.Empty(vm.ModsPage.Visible);
    }

    [Fact]
    public void Refresh_keeps_the_same_rows_and_selection()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        var (list, row) = (vm.ModsPage.Visible, vm.ModsPage.Visible[1]);
        vm.ModsPage.Selected = row;
        row.Enabled = false;
        Assert.Same(list, vm.ModsPage.Visible);
        Assert.Same(row, vm.ModsPage.Selected);
    }

    [Fact]
    public void Save_then_switch_profile_and_undo()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "Both"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.True(vm.ModsPage.ProfileChanged);
        vm.ModsPage.NewProfileName = "Only b"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Assert.False(vm.ModsPage.ProfileChanged);

        vm.ModsPage.SelectedProfile = "Both";
        Assert.All(app.Game.Scan(), m => Assert.True(m.Enabled));
        vm.UndoCommand.Execute(null);
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.Equal("Only b", vm.ModsPage.SelectedProfile);
        Assert.Equal("Only b", app.Open().ModsPage.SelectedProfile);   // remembered
    }

    [Fact]
    public void Apply_profile_reports_missing_mods()
    {
        var dir = app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "One"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[1].Enabled = false;
        vm.ModsPage.NewProfileName = "Two"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Directory.Delete(dir, true);
        vm.ModsPage.SelectedProfile = "One";
        Assert.Contains("Not installed: a", vm.Notice!.Text);
        Assert.True(app.Game.Mod("b").Enabled);
    }

    [Fact]
    public void Refused_profile_switch_keeps_the_old_profile_selected()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "On"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        vm.ModsPage.NewProfileName = "Off"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        app.Isaac.Running = true;
        vm.ModsPage.SelectedProfile = "On";
        Assert.Equal("Off", vm.ModsPage.SelectedProfile);
        Assert.False(app.Game.Mod("a").Enabled);
    }

    [Fact]
    public void Deleted_profile_can_be_undone()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "P"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.DeleteProfileCommand.Execute(null);
        Assert.Empty(vm.ModsPage.Profiles);
        vm.UndoCommand.Execute(null);
        Assert.Equal(["P"], vm.ModsPage.Profiles);
    }

    [Fact]
    public void Switched_mod_stays_in_a_filtered_list_until_the_filter_changes()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b"); app.Game.AddMod("c");
        var vm = app.Open();
        vm.ModsPage.Filter = ModFilter.On;
        vm.ModsPage.Visible[1].Enabled = false;
        Assert.Equal(["a", "b", "c"], Names(vm));   // so a second click can't hit the next mod
        vm.ModsPage.Query = "b";
        Assert.Empty(Names(vm));
        vm.ModsPage.Query = "";
        vm.ModsPage.Visible[0].Enabled = false;
        vm.CurrentPage = "diagnose"; vm.CurrentPage = "mods";
        Assert.Equal(["c"], Names(vm));
    }

    [Fact]
    public void Many_missing_mods_are_summed_up()
    {
        for (var i = 0; i < 9; i++) app.Game.AddMod($"m{i}");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "All"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        for (var i = 0; i < 9; i++) Directory.Delete(Path.Combine(app.Game.Paths.ModsDir, $"m{i}"), true);
        vm.ModsPage.NewProfileName = "None"; vm.Refresh(); vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.SelectedProfile = "All";
        Assert.EndsWith("Not installed: m0, m1, m2 and 6 more.", vm.Notice!.Text);
    }

    [Fact]
    public void Damaged_profiles_are_reported()
    {
        Directory.CreateDirectory(app.DataDir);
        File.WriteAllText(Path.Combine(app.DataDir, "profiles.json"), "{ nonsense");
        Assert.Contains("profiles file was damaged", app.Open().Notice!.Text);
    }
}

public sealed class MainViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public async Task First_run_without_game_asks_for_game_folder()
    {
        app.Installed = false;
        app.Game.AddMod("a");
        var vm = app.Open();
        Assert.True(vm.NeedsGame);
        app.Dialogs.Folder = app.Game.Root;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.True(vm.NeedsGame);
        Assert.Contains("isaac-ng.exe", vm.Notice!.Text);
        app.Dialogs.Folder = app.Game.Paths.GameDir;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.False(vm.NeedsGame);
        Assert.Single(vm.ModsPage.Visible);
        Assert.False(app.Open().NeedsGame);   // remembered
    }

    [Fact]
    public async Task Play_without_launcher_asks_where_it_is_and_remembers()
    {
        var vm = app.Open();
        await vm.PlayCommand.ExecuteAsync(null);   // dialog cancelled
        Assert.Empty(app.Started);
        app.Dialogs.File = Path.Combine(app.Game.Root, "REPENTOGONLauncher.exe");
        File.WriteAllText(app.Dialogs.File, "");
        await vm.PlayCommand.ExecuteAsync(null);
        await app.Open().PlayCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Started.Count);
        Assert.Equal(2, app.Dialogs.Asked);
    }

    [Fact]
    public async Task Play_backs_up_saves_first_and_still_starts_if_that_fails()
    {
        app.AddSave("11");
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.False(Assert.Single(vm.BackupsPage.Backups).Manual);

        var save = Directory.GetFiles(Path.Combine(app.Game.Paths.SteamDir!, "userdata"), "*", SearchOption.AllDirectories)[0];
        using (File.Open(save, FileMode.Open, FileAccess.Read, FileShare.None)) await vm.PlayCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Started.Count);
        Assert.Contains("could not be backed up", vm.Notice!.Text);
    }

    [Fact]
    public async Task Play_while_running_says_so()
    {
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        app.Isaac.Running = true;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Empty(app.Started);
        Assert.Equal("Isaac is already running.", vm.Notice!.Text);
    }

    [Fact]
    public void Launch_mode_is_remembered()
    {
        app.Open().LaunchMode = LaunchMode.Vanilla;
        Assert.Equal(LaunchMode.Vanilla, app.Open().LaunchMode);
    }

    [Fact]
    public void Mods_added_outside_the_app_appear_after_refresh()
    {
        var vm = app.Open();
        app.Game.AddMod("new");
        vm.Refresh();
        Assert.Single(vm.ModsPage.Visible);
    }

    [Fact]
    public void Locked_log_still_shows_the_mods()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        using var locked = File.Open(Path.Combine(app.Game.Paths.DocsDir, "log.txt"), FileMode.Open, FileAccess.Read, FileShare.None);
        var vm = app.Open();
        Assert.Single(vm.ModsPage.Visible);
        vm.ModsPage.Query = "a";
        Assert.Single(vm.ModsPage.Visible);
        Assert.Equal("The log can't be read right now.", vm.DiagnosePage.Summary);
        Assert.False(vm.DiagnosePage.AllClear);
    }

    [Fact]
    public void Locked_settings_do_not_stop_the_app_and_are_not_overwritten()
    {
        app.Game.AddMod("a");
        app.Open().LaunchMode = LaunchMode.Vanilla;
        var file = Path.Combine(app.DataDir, "settings.json");
        MainViewModel vm;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) vm = app.Open();
        Assert.Contains("settings", vm.Notice!.Text);
        Assert.Single(vm.ModsPage.Visible);
        vm.ModsPage.NewProfileName = "x"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Assert.Equal(LaunchMode.Vanilla, app.Open().LaunchMode);
    }

    [Fact]
    public async Task Broken_file_picker_does_not_close_the_app()
    {
        app.Installed = false;
        var vm = app.Open();
        app.Dialogs.Fails = true;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.NotNull(vm.Notice);
    }

    [Fact]
    public async Task Play_warns_when_main_saves_are_missing()
    {
        app.AddRepentogonData();
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Single(app.Started);
        Assert.Contains("main saves were not found", vm.Notice!.Text);
    }
}

public sealed class DiagnoseViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public void Diagnose_never_turns_anything_off_by_itself()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open(); vm.Refresh();
        Assert.Single(vm.DiagnosePage.Findings);
        Assert.True(app.Game.Mod("a").Enabled);
    }

    [Fact]
    public void Turn_off_removes_finding_and_offers_undo()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        vm.DiagnosePage.TurnOffCommand.Execute(vm.DiagnosePage.Findings[0]);
        Assert.Empty(vm.DiagnosePage.Findings);
        Assert.Equal(0, vm.ProblemCount);
        vm.UndoCommand.Execute(null);
        Assert.Single(vm.DiagnosePage.Findings);
    }

    [Fact]
    public void Ignore_lasts_until_a_newer_log()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        vm.DiagnosePage.IgnoreCommand.Execute(vm.DiagnosePage.Findings[0]);
        Assert.Equal(0, vm.ProblemCount);
        Assert.Empty(app.Open().DiagnosePage.Findings);
        app.WriteLog("2027-01-02 12:00:00", "a");
        vm.Refresh();
        Assert.Single(vm.DiagnosePage.Findings);
    }

    [Fact]
    public void New_log_refreshes_findings_after_game_closes()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        app.Isaac.Running = true; vm.CheckGame();
        Assert.True(vm.IsGameRunning);
        app.WriteLog("2027-01-01 12:00:00", "a");
        app.Isaac.Running = false; vm.CheckGame();
        Assert.Equal(1, vm.ProblemCount);
    }

    [Fact]
    public void No_log_says_play_once_first()
    {
        var page = app.Open().DiagnosePage;
        Assert.Equal("No log yet. Play once, then this page shows what broke.", page.Summary);
    }

    [Fact]
    public void Unknown_finding_has_no_turn_off_button()
    {
        app.WriteLog("2027-01-01 12:00:00", "gone_1");
        var f = Assert.Single(app.Open().DiagnosePage.Findings);
        Assert.False(f.CanTurnOff);
        Assert.Equal("gone_1", f.Title);
    }

    [Fact]
    public async Task Report_contains_no_user_name_or_full_paths()
    {
        app.Game.AddMod("a", "Apple"); app.WriteLog("2027-01-01 12:00:00", "a");
        await app.Open().DiagnosePage.CopyReportCommand.ExecuteAsync(null);
        Assert.Contains("Apple", app.Dialogs.Copied);
        Assert.Contains("mods/a/main.lua:5: boom", app.Dialogs.Copied);
        Assert.DoesNotContain("someone", app.Dialogs.Copied);
        Assert.DoesNotContain(":/", app.Dialogs.Copied);
        Assert.DoesNotContain(@":\", app.Dialogs.Copied);
    }

    [Fact]
    public async Task Busy_clipboard_is_explained()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        app.Dialogs.Fails = true;
        await vm.DiagnosePage.CopyReportCommand.ExecuteAsync(null);
        Assert.Equal("The report couldn't be copied. Try again.", vm.Notice!.Text);
    }

    [Theory]
    [InlineData(@"cannot open 'C:\Users\someone'")]
    [InlineData(@"C:\\Users\\someone\\Documents\\x.dat missing")]
    [InlineData("C:/Users//someone/x.dat")]
    [InlineData(@"open \\NAS\someone\x.dat")]
    [InlineData(@"C:\Users\some one\mods\a\main.lua:3: no")]
    public void Report_lines_lose_the_user_name(string line)
    {
        var clean = DiagnoseViewModel.WithoutPaths(line);
        Assert.DoesNotContain("someone", clean);
        Assert.DoesNotContain("some one", clean);
        Assert.DoesNotContain("C:", clean);
    }

    [Fact]
    public void Report_lines_lose_this_users_name_but_keep_the_rest()
    {
        Assert.DoesNotContain(Environment.UserName, DiagnoseViewModel.WithoutPaths($"hello {Environment.UserName}!"));
        Assert.Equal("see https://example.com/help at mods/a/b.lua:5: boom", DiagnoseViewModel.WithoutPaths("see https://example.com/help at D:/Steam Games/mods/a/b.lua:5: boom"));
    }

    [Fact]
    public void Empty_log_is_not_called_fine()
    {
        File.WriteAllText(Path.Combine(app.Game.Paths.DocsDir, "log.txt"), "");
        var page = app.Open().DiagnosePage;
        Assert.False(page.AllClear);
        Assert.Equal("The log is empty. Play once, then this page shows what broke.", page.Summary);
    }
}

public sealed class BackupsViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public void Back_up_now_adds_a_manual_backup()
    {
        app.AddSave("11");
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.True(Assert.Single(vm.BackupsPage.Backups).Manual);
    }

    [Fact]
    public void Backup_failure_shows_reason_and_lists_nothing_new()
    {
        app.AddSave("11");
        var vm = app.Open();
        app.Isaac.Running = true;
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("Close Isaac first. Nothing was changed.", vm.Notice!.Text);
        Assert.Empty(vm.BackupsPage.Backups);
    }

    [Fact]
    public void Nothing_to_back_up_says_so()
    {
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("No Isaac saves were found.", vm.Notice!.Text);
    }

    [Fact]
    public void Several_steam_accounts_ask_which_one_once()
    {
        app.AddSave("11"); app.AddSave("22");
        var vm = app.Open();
        Assert.True(vm.BackupsPage.NeedsAccount);
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Empty(vm.BackupsPage.Backups);
        vm.BackupsPage.Account = "22";
        Assert.False(vm.BackupsPage.NeedsAccount);
        Assert.Equal("22", app.Open().BackupsPage.Account);
    }

    [Fact]
    public void Backup_without_main_saves_says_so()
    {
        app.AddRepentogonData();
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("Only REPENTOGON's extra data was backed up. Your main saves were not found.", vm.Notice!.Text);
    }
}
