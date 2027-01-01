using Avalonia.Headless.XUnit;
using BasementKeeper.App.Controls;
using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;

namespace BasementKeeper.App.Tests;

public sealed class WorkshopPageTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    static string[] Titles(MainViewModel vm) => [.. vm.WorkshopPage.Cards.Select(c => c.Title)];

    [Fact]
    public async Task Steam_is_only_asked_once_the_page_is_opened()
    {
        app.Steam.Titles.AddRange(["Apple", "Berry"]);
        var vm = app.Open();
        Assert.Empty(app.Steam.Asked);
        vm.CurrentPage = "workshop"; vm.CurrentPage = "mods"; vm.CurrentPage = "workshop";
        Assert.Equal(["|Popular|1"], app.Steam.Asked);
        Assert.Equal(["Apple", "Berry"], Titles(vm));
        vm.WorkshopPage.Query = " berry ";
        await vm.WorkshopPage.SearchCommand.ExecuteAsync(null);
        Assert.Equal(["Berry"], Titles(vm));
        Assert.Equal((2, "berry|Best|1"), (app.Steam.Asked.Count, app.Steam.Asked[^1]));   // words are ranked by how well they match
        vm.WorkshopPage.Sort = WorkshopSort.Popular;
        Assert.Equal("berry|Popular|1", app.Steam.Asked[^1]);   // unless chosen otherwise
        vm.WorkshopPage.Sort = WorkshopSort.Best; vm.WorkshopPage.Query = "";
        await vm.WorkshopPage.SearchCommand.ExecuteAsync(null);
        Assert.Equal((WorkshopSort.Popular, "|Popular|1"), (vm.WorkshopPage.Sort, app.Steam.Asked[^1]));
        vm.WorkshopPage.Query = "berry"; vm.WorkshopPage.Sort = WorkshopSort.Newest;
        Assert.Equal("berry|Newest|1", app.Steam.Asked[^1]);
        vm.WorkshopPage.Query = "zzz";
        await vm.WorkshopPage.SearchCommand.ExecuteAsync(null);
        Assert.Equal("Nothing on the Workshop matches that.", vm.WorkshopPage.Message);
    }

    [Fact]
    public async Task More_adds_the_next_page()
    {
        app.Steam.Titles.AddRange(Enumerable.Range(0, 60).Select(i => $"Mod {i:00}"));
        var vm = app.Open(); vm.CurrentPage = "workshop";
        Assert.Equal(50, vm.WorkshopPage.Cards.Count);
        Assert.True(vm.WorkshopPage.HasMore);
        await vm.WorkshopPage.MoreCommand.ExecuteAsync(null);
        Assert.Equal(60, Titles(vm).Distinct().Count());
        Assert.False(vm.WorkshopPage.HasMore);
    }

    [Fact]
    public async Task A_slow_old_search_never_replaces_a_newer_one()
    {
        app.Steam.Titles.AddRange(["Apple", "Berry"]);
        var vm = app.Open();
        var slow = app.Steam.Wait = new();
        vm.CurrentPage = "workshop";
        Assert.True(vm.WorkshopPage.IsBusy);
        app.Steam.Wait = null;
        vm.WorkshopPage.Query = "berry";
        await vm.WorkshopPage.SearchCommand.ExecuteAsync(null);
        slow.SetResult();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(["Berry"], Titles(vm));
        Assert.False(vm.WorkshopPage.IsBusy);
    }

    [Fact]
    public async Task Subscribing_says_what_happens_next_and_can_be_undone()
    {
        app.Steam.Titles.Add("Apple");
        var vm = app.Open(); vm.CurrentPage = "workshop";
        var card = vm.WorkshopPage.Cards[0];
        Assert.Equal("Subscribe", card.ButtonText);
        await vm.WorkshopPage.ToggleCommand.ExecuteAsync(card);
        Assert.Equal("Unsubscribe", card.ButtonText);
        Assert.Contains("Apple", app.Steam.Subscribed);
        Assert.Equal("Subscribed to Apple. Isaac adds it the next time it starts.", vm.Notice!.Text);
        vm.UndoCommand.Execute(null);
        Assert.Empty(app.Steam.Subscribed);
        Assert.False(card.Subscribed);
        app.Steam.Down = true;
        await vm.WorkshopPage.ToggleCommand.ExecuteAsync(card);
        Assert.False(card.Subscribed);
        Assert.Equal("Start Steam first.", vm.Notice!.Text);
    }

    [Fact]
    public async Task Without_Steam_the_page_says_so_and_can_try_again()
    {
        app.Steam.Titles.Add("Apple"); app.Steam.Down = true;
        var vm = app.Open(); vm.CurrentPage = "workshop";
        Assert.Equal("Start Steam first.", vm.WorkshopPage.Message);
        app.Steam.Down = false;
        await vm.WorkshopPage.SearchCommand.ExecuteAsync(null);
        Assert.Null(vm.WorkshopPage.Message);
        Assert.Single(vm.WorkshopPage.Cards);
    }

    [Fact]
    public async Task Play_lets_go_of_Steam_first()
    {
        var vm = app.Open(); vm.LaunchMode = LaunchMode.Vanilla;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Equal((1, 1), (app.Steam.Closed, app.Started.Count));
    }
}

public sealed class RepentogonPageTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    string Ini => Path.Combine(Path.GetDirectoryName(app.Game.Paths.DocsDir)!, "repentogon_launcher.ini");
    static OptionRow Row(MainViewModel vm, string key) => vm.RepentogonPage.LauncherOptions.Concat(vm.RepentogonPage.GameOptions).Single(o => o.Option.Key == key);
    MainViewModel OpenWithLauncher()
    {
        var exe = Path.Combine(app.Game.Root, "REPENTOGONLauncher.exe");
        File.WriteAllText(exe, ""); File.WriteAllText(Ini, "[Repentogon]\nUpdate = 1\n[Vanilla]\nLuaDebug = 0\n");
        new SettingsStore(app.DataDir).Save(new Settings(LauncherPath: exe));
        return app.Open();
    }

    [Fact]
    public void Switches_change_the_launchers_own_file_and_undo_changes_it_back()
    {
        var vm = OpenWithLauncher();
        Assert.True(Row(vm, "Update").IsOn);
        Row(vm, "Update").FlipCommand.Execute(null);
        Assert.Contains("Update = 0", File.ReadAllText(Ini));
        Assert.False(Row(vm, "Update").IsOn);
        vm.UndoCommand.Execute(null);
        Assert.Contains("Update = 1", File.ReadAllText(Ini));
        Assert.True(Row(vm, "Update").IsOn);
    }

    [Fact]
    public void Dangerous_switches_ask_first()
    {
        var vm = OpenWithLauncher();
        var row = Row(vm, "LuaDebug");
        row.FlipCommand.Execute(null);
        Assert.True(row.IsAsking); Assert.False(row.IsOn);
        Assert.Contains("LuaDebug = 0", File.ReadAllText(Ini));
        row.CancelCommand.Execute(null);
        Assert.False(row.IsAsking);
        row.FlipCommand.Execute(null); row.ConfirmCommand.Execute(null);
        Assert.Contains("LuaDebug = 1", File.ReadAllText(Ini));
        row.FlipCommand.Execute(null);   // off needs no question
        Assert.Contains("LuaDebug = 0", File.ReadAllText(Ini));
    }

    [Fact]
    public void While_the_launcher_is_open_nothing_changes_and_Play_says_so()
    {
        var vm = OpenWithLauncher();
        app.Launcher.Running = true;
        Row(vm, "Update").FlipCommand.Execute(null);
        Assert.Equal("Close the REPENTOGON launcher first. Nothing was changed.", vm.Notice!.Text);
        Assert.True(Row(vm, "Update").IsOn);
        vm.PlayCommand.Execute(null);
        vm.RepentogonPage.UpdateRepentogonCommand.Execute(null);
        Assert.Empty(app.Started);
        Assert.Contains("already open", vm.Notice!.Text);
    }

    [Fact]
    public async Task Update_goes_through_the_launcher()
    {
        var vm = OpenWithLauncher();
        await vm.RepentogonPage.UpdateRepentogonCommand.ExecuteAsync(null);
        Assert.Contains("--force-repentogon-update", Assert.Single(app.Started).Arguments);
        await vm.RepentogonPage.OpenLauncherCommand.ExecuteAsync(null);
        Assert.Empty(app.Started[1].Arguments);
    }

    [Fact]
    public void Missing_files_hide_the_switches()
    {
        var vm = app.Open();
        Assert.False(vm.RepentogonPage.HasLauncherOptions);
        Assert.False(vm.RepentogonPage.HasGameOptions);
        Assert.Equal("REPENTOGON isn't installed.", vm.RepentogonPage.Status);
    }
}

public sealed class SettingsPageTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public async Task Backups_before_playing_can_be_switched_off_and_limited()
    {
        app.AddSave("11");
        var vm = app.Open(); vm.LaunchMode = LaunchMode.Vanilla;
        Assert.True(vm.SettingsPage.BackUpOnPlay);
        vm.SettingsPage.BackupsToKeep = 10;
        for (var i = 0; i < 12; i++) await vm.PlayCommand.ExecuteAsync(null);
        Assert.Equal(10, vm.BackupsPage.Backups.Count);
        vm.SettingsPage.FlipBackUpCommand.Execute(null);
        var again = app.Open();
        Assert.Equal((false, 10), (again.SettingsPage.BackUpOnPlay, again.SettingsPage.BackupsToKeep));
        var newest = again.BackupsPage.Backups[0];
        await again.PlayCommand.ExecuteAsync(null);
        Assert.Equal(newest, again.BackupsPage.Backups[0]);
        Assert.Equal(13, app.Started.Count);
    }

    [Fact]
    public async Task Launcher_must_be_the_launcher()
    {
        var vm = app.Open();
        app.Dialogs.File = Path.Combine(app.Game.Root, "other.exe"); File.WriteAllText(app.Dialogs.File, "");
        await vm.ChooseLauncherCommand.ExecuteAsync(null);
        Assert.Null(vm.SettingsPage.LauncherPath);
        app.Dialogs.File = Path.Combine(app.Game.Root, "REPENTOGONLauncher.exe"); File.WriteAllText(app.Dialogs.File, "");
        await vm.ChooseLauncherCommand.ExecuteAsync(null);
        Assert.Equal(app.Dialogs.File, vm.SettingsPage.LauncherPath);
    }

    [Fact]
    public void Ignored_problems_can_come_back()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        vm.DiagnosePage.IgnoreCommand.Execute(vm.DiagnosePage.Findings[0]);
        Assert.Equal(0, vm.ProblemCount);
        vm.SettingsPage.ForgetIgnoredCommand.Execute(null);
        Assert.Equal(1, vm.ProblemCount);
    }
}

public sealed class CrashAndCauseTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    string[] On => [.. app.Game.Scan().Where(m => m.Enabled).Select(m => m.Folder)];

    [Fact]
    public void Crash_finder_runs_from_start_to_found()
    {
        foreach (var f in new[] { "a", "b", "c", "d" }) app.Game.AddMod(f);
        var vm = app.Open();
        var page = vm.DiagnosePage.Crash;
        Assert.Contains("about 2 rounds", page.Intro);
        page.StartCommand.Execute(null);
        Assert.Equal("Round 1", page.Title);
        vm = app.Open(); page = vm.DiagnosePage.Crash;   // restarted halfway
        Assert.True(page.IsTesting);
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.Equal(2, On.Length);
        Assert.Contains("crash finder", vm.Notice!.Text);
        page.BrokeCommand.Execute(null); page.FineCommand.Execute(null);
        Assert.True(page.IsFound);
        Assert.Equal("b", page.Title);
        Assert.Equal(["a", "c", "d"], On);
        page.PutBackCommand.Execute(null);
        Assert.Equal(4, On.Length);
        Assert.True(page.IsIdle);
    }

    [Fact]
    public async Task Reinstall_replaces_the_files_and_undo_brings_them_back()
    {
        var dir = app.Game.AddMod("a_10", id: "10"); app.Game.AddMod("b"); app.WriteLog("2027-01-01 12:00:00", "a_10", "b");
        File.WriteAllText(Path.Combine(dir, "main.lua"), "bad");
        var copy = Directory.CreateDirectory(Path.Combine(app.Game.Paths.GameDir, "..", "..", "workshop", "content", "250900", "10")).FullName;
        File.Copy(Path.Combine(dir, "metadata.xml"), Path.Combine(copy, "metadata.xml")); File.WriteAllText(Path.Combine(copy, "main.lua"), "good");
        var vm = app.Open();
        var row = vm.DiagnosePage.Findings.Single(f => f.Title == "a_10");
        Assert.True(row.CanReinstall);
        Assert.False(vm.DiagnosePage.Findings.Single(f => f.Title == "b").CanReinstall);
        await vm.DiagnosePage.ReinstallCommand.ExecuteAsync(row);
        Assert.Equal("good", File.ReadAllText(Path.Combine(dir, "main.lua")));
        vm.UndoCommand.Execute(null);
        Assert.Equal("bad", File.ReadAllText(Path.Combine(dir, "main.lua")));
    }

    [Fact]
    public async Task Cause_names_a_missing_mod_first_and_marks_a_guess_as_one()
    {
        app.Game.AddMod("a", id: "1"); app.Game.AddMod("lib", "Lib", id: "2", enabled: false);
        var dir = Directory.CreateDirectory(Path.Combine(app.Game.Paths.GameDir, "Repentogon")).FullName;
        File.WriteAllText(Path.Combine(dir, "isaac-ng.exe"), ""); File.WriteAllText(Path.Combine(dir, "rgon_changelog.txt"), "v2.0.0 -");
        app.WriteLog(DateTime.UtcNow.AddMinutes(1).ToString("yyyy-MM-dd HH:mm:ss"), "a");
        var log = Path.Combine(app.Game.Paths.DocsDir, "log.txt");
        Assert.Null(app.Open().DiagnosePage.Findings[0].Cause);   // that run was without REPENTOGON
        File.AppendAllText(log, "[INFO] - \tC:\\x\\Repentogon\\isaac-ng.exe\n");
        var vm = app.Open();
        Assert.StartsWith("Possible cause: REPENTOGON changed to 2.0.0 on ", vm.DiagnosePage.Findings[0].Cause);
        Assert.Contains("is a guess", vm.DiagnosePage.Findings[0].Cause);
        app.Steam.Needs["1"] = [("2", "Lib")];
        await vm.ModsPage.CheckSteamCommand.ExecuteAsync(null);
        vm.Refresh();
        Assert.Equal("Possible cause: it needs Lib, which is off.", vm.DiagnosePage.Findings[0].Cause);
    }
}

public class PictureTests
{
    [AvaloniaFact]
    public void Animated_gifs_show_their_first_frame()
    {
        var gif = Convert.FromBase64String("R0lGODlhBAAEAPEAAAAAAP8AAAD/AAAA/yH/C05FVFNDQVBFMi4wAwEAAAAh+QQACgAAACwAAAAABAAEAAACDQzDMAzDMAzDMAzDMAUAIfkEAAoAAAAsAAAAAAQABAAAAg0URVEURVEURVEURVEFADs=");
        using var picture = ModThumb.Decode(new MemoryStream(gif), 2);
        Assert.NotNull(picture);
        Assert.Null(ModThumb.Decode(new MemoryStream([1, 2, 3]), 2));
    }
}
