using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;

namespace BasementKeeper.App.Tests;

public sealed class LaunchTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    string Run => Path.Combine(app.Game.Paths.SteamDir!, "userdata", "11", "250900", "remote", "rep+gamestate1.dat");
    MainViewModel OpenWithRun()
    {
        app.Game.AddMod("a", "Apple"); app.Game.AddMod("b", "Berry"); app.AddLauncher(); app.AddSave("11"); File.WriteAllText(Run, "run");
        return app.Open();
    }

    [Fact]
    public async Task Play_stops_when_a_saved_run_would_be_lost()
    {
        var vm = OpenWithRun();
        vm.SetEnabled(vm.Mods.Single(m => m.Folder == "a"), false);
        Assert.Contains("unfinished run in slot 1", vm.Notice!.Text);
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Empty(app.Started);
        Assert.Contains("Now off: Apple.", vm.RunWarning!.Text);

        vm.PutModsBackCommand.Execute(null);
        Assert.Null(vm.RunWarning); Assert.All(vm.Mods, m => Assert.True(m.Enabled));
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Single(app.Started);
    }

    [Fact]
    public async Task Playing_anyway_needs_a_backup_of_the_run()
    {
        var vm = OpenWithRun();
        vm.SettingsPage.FlipBackUpCommand.Execute(null);   // even if backups are off
        vm.SetEnabled(vm.Mods[0], false);
        await vm.PlayCommand.ExecuteAsync(null);
        using (File.Open(Run, FileMode.Open, FileAccess.Read, FileShare.None)) await vm.PlayAnywayCommand.ExecuteAsync(null);
        Assert.Empty(app.Started); Assert.Contains("wasn't started", vm.Notice!.Text);

        await vm.PlayAnywayCommand.ExecuteAsync(null);
        Assert.Single(app.Started);
        Assert.Contains("unfinished run", Assert.Single(vm.BackupsPage.Backups).Detail);
    }

    [Fact]
    public async Task Cancel_leaves_everything_alone()
    {
        var vm = OpenWithRun();
        vm.SetEnabled(vm.Mods[0], false);
        await vm.PlayCommand.ExecuteAsync(null);
        vm.CancelPlayCommand.Execute(null);
        Assert.Null(vm.RunWarning); Assert.Empty(app.Started); Assert.False(vm.Mods[0].Enabled);
    }

    [Fact]
    public void A_run_comes_back_from_a_backup_and_can_go_again()
    {
        var vm = OpenWithRun(); var page = vm.BackupsPage;
        page.BackUpNowCommand.Execute(null); File.Delete(Run);
        page.ChooseCommand.Execute(page.Backups[0]);
        Assert.True(page.ChosenHasRun);
        app.Launcher.Running = true; page.RestoreRunCommand.Execute(null);
        Assert.False(File.Exists(Run));
        app.Launcher.Running = false; page.RestoreRunCommand.Execute(null);
        Assert.Equal("run", File.ReadAllText(Run)); Assert.Null(page.Chosen); Assert.Equal(2, page.Backups.Count);
        vm.UndoCommand.Execute(null);
        Assert.False(File.Exists(Run));
    }

    [Fact]
    public async Task Progress_shows_until_Isaac_runs()
    {
        app.AddLauncher(); var vm = app.Open();
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Contains("--stealth-mode", app.Started.Single().Arguments);
        string? Now(params string[] log) { app.LauncherSays(log); vm.CheckGame(); return vm.Launch.Text; }
        app.Launcher.Running = true;
        Assert.Equal("Opening the launcher", vm.Launch.Text);
        Assert.Equal("Updating mods", Now("[MODUPDATER] Found 2 subscribed items."));
        Assert.Equal("Starting Isaac", Now("[MODUPDATER] DONE: Updated Stats+ to version 2", "Starting injector"));
        app.Isaac.Running = true;
        Assert.Equal("Isaac is running", Now("[MODUPDATER] DONE: Updated Stats+ to version 2", "Starting injector"));
        Assert.Equal("Stats+ was updated.", vm.Notice!.Text);
        app.Isaac.Running = false; vm.CheckGame();
        Assert.Null(vm.Launch.Text);
    }

    [Fact]
    public async Task A_crash_right_at_the_start_is_told()
    {
        app.AddLauncher(); var vm = app.Open();
        await vm.PlayCommand.ExecuteAsync(null);
        app.LauncherSays("Waiting for isaac-ng.exe main thread to return", "isaac-ng.exe exited with exit code 0xcfffffff"); vm.CheckGame();
        Assert.Contains("stopped with an error", vm.Notice!.Text);
    }

    [Fact]
    public async Task A_launcher_that_fails_says_why()
    {
        app.AddLauncher(); var vm = app.Open();
        await vm.PlayCommand.ExecuteAsync(null);
        app.LauncherSays("[ERROR] [x] Failed to launch game: The installation is broken! (2)"); vm.CheckGame();
        Assert.Equal("Isaac didn't start. The launcher says: The installation is broken!", vm.Notice!.Text);
        Assert.Null(vm.Launch.Text);
    }

    [Fact]
    public void Installing_REPENTOGON_closes_the_launcher_afterwards_and_never_starts_Isaac()
    {
        app.AddLauncher(); var vm = app.Open();
        vm.RepentogonPage.UpdateRepentogonCommand.Execute(null);
        Assert.DoesNotContain("--stealth-mode", app.Started.Single().Arguments);
        app.Launcher.Running = true;
        app.LauncherSays("RepentogonInstaller::InstallRepentogonThread: successfully installed Repentogon"); vm.CheckGame();
        Assert.Equal(1, app.LauncherClosed);
        app.Launcher.Running = false; vm.CheckGame();
        Assert.Equal("REPENTOGON is installed.", vm.Notice!.Text); Assert.Null(vm.Launch.Text);
    }

    [Fact]
    public void Installing_waits_until_the_launcher_would_not_start_Isaac_by_itself()
    {
        app.AddLauncher(); File.WriteAllText(Path.Combine(app.Game.Paths.DocsDir, "..", "repentogon_launcher.ini"), "[General]\nStealthMode = 1\n");
        var vm = app.Open();
        vm.RepentogonPage.UpdateRepentogonCommand.Execute(null); vm.RepentogonPage.OpenLauncherCommand.Execute(null);
        Assert.Empty(app.Started); Assert.Contains("Start Isaac when the launcher opens", vm.Notice!.Text);
    }

    [Fact]
    public void Lua_memory_and_logs_are_within_reach()
    {
        app.AddLauncher(); var ini = Path.Combine(app.Game.Paths.DocsDir, "..", "repentogon_launcher.ini");
        File.WriteAllText(ini, "[Vanilla]\nLuaHeapSize = 1500M\n");
        var vm = app.Open(); var page = vm.RepentogonPage;
        Assert.Equal("1500M", page.LuaMemory!.Value); Assert.Contains(page.LuaMemory, page.LuaMemories);
        page.PickLuaMemoryCommand.Execute(page.LuaMemories.Single(m => m.Value == "2048M"));
        Assert.Contains("LuaHeapSize = 2048M", File.ReadAllText(ini));
        vm.UndoCommand.Execute(null);
        Assert.Contains("LuaHeapSize = 1500M", File.ReadAllText(ini)); Assert.Equal("1500M", page.LuaMemory!.Value);

        page.OpenLogsCommand.Execute(null);
        Assert.Equal(Path.Combine(app.Game.Root, "launcher"), app.Dialogs.Opened);
        page.OpenRepentogonLogsCommand.Execute(null);
        Assert.Equal(Path.Combine(app.Game.Paths.GameDir, "Repentogon"), app.Dialogs.Opened);
    }

    [Fact]
    public async Task The_launcher_is_only_downloaded_after_a_second_click()
    {
        var vm = app.Open(); var page = vm.RepentogonPage;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Equal(("repentogon", false), (vm.CurrentPage, page.HasLauncher)); Assert.Empty(app.Started);
        app.Download.Down = true; await page.FindLauncherCommand.ExecuteAsync(null);
        Assert.Equal("No connection.", vm.Notice!.Text); Assert.Null(page.OfferText);
        app.Download.Down = false; await page.FindLauncherCommand.ExecuteAsync(null);
        Assert.Equal("Version v9, 21 MB, from github.com/TeamREPENTOGON.", page.OfferText); Assert.False(page.HasLauncher);
        await page.DownloadLauncherCommand.ExecuteAsync(null);
        Assert.True(page.HasLauncher); Assert.Null(page.OfferText);
        await vm.PlayCommand.ExecuteAsync(null); Assert.Single(app.Started);
    }
}
