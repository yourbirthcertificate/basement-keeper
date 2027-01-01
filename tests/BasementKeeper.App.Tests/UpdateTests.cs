using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App.Tests;

public sealed class UpdateTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public async Task A_new_version_is_offered_and_nothing_happens_without_a_click()
    {
        app.Updates.Newer = "9.1.0";
        var vm = app.Open();
        await vm.Updates.CheckAtStart();
        Assert.Equal("9.1.0", vm.Updates.NewVersion); Assert.Equal(0, app.Updates.Restarts); Assert.Null(vm.Notice);
        await vm.Updates.InstallCommand.ExecuteAsync(null);
        Assert.Equal((1, 1), (app.Updates.Restarts, app.Steam.Closed));   // Steam's helper runs from the same folder
    }

    [Fact]
    public async Task Checking_at_the_start_can_be_turned_off_and_stays_quiet_when_offline()
    {
        app.Updates.Down = true;
        var vm = app.Open();
        await vm.Updates.CheckAtStart();
        Assert.Null(vm.Notice);
        vm.Updates.FlipAutomaticCommand.Execute(null);
        var again = app.Open();
        Assert.False(again.Updates.Automatic);
        await again.Updates.CheckAtStart();
        Assert.Equal(1, app.Updates.Checks);
        await again.Updates.CheckCommand.ExecuteAsync(null);   // asked for, so it says why not
        Assert.Equal("GitHub couldn't be reached.", again.Updates.Text);
    }

    [Fact]
    public async Task Says_when_there_is_nothing_new()
    {
        var vm = app.Open();
        await vm.Updates.CheckCommand.ExecuteAsync(null);
        Assert.Equal("You have the newest version.", vm.Updates.Text);
    }

    [Fact]
    public async Task A_failed_download_restarts_nothing()
    {
        app.Updates.Newer = "9.1.0"; var vm = app.Open();
        await vm.Updates.CheckAtStart();
        app.Updates.Down = true; await vm.Updates.InstallCommand.ExecuteAsync(null);
        Assert.Equal(0, app.Updates.Restarts); Assert.Equal("The download stopped.", vm.Updates.Text); Assert.False(vm.Updates.IsBusy);
    }

    [Fact]
    public async Task Waits_while_the_launcher_is_working()
    {
        app.AddLauncher(); app.Updates.Newer = "9.1.0"; var vm = app.Open();
        await vm.Updates.CheckAtStart();
        await vm.PlayCommand.ExecuteAsync(null);
        await vm.Updates.InstallCommand.ExecuteAsync(null);
        Assert.Equal(0, app.Updates.Restarts); Assert.Contains("Isaac is starting", vm.Updates.Text);
    }

    [Fact]
    public async Task A_copy_without_installer_points_to_GitHub()
    {
        app.Updates.Installed = false; var vm = app.Open();
        await vm.Updates.CheckAtStart();
        Assert.Equal(0, app.Updates.Checks); Assert.False(vm.Updates.CanUpdate);
        vm.Updates.OpenPageCommand.Execute(null);
        Assert.Equal("https://github.com/yourbirthcertificate/basement-keeper/releases/latest", app.Dialogs.Opened);
    }

    [AvaloniaFact]
    public void The_sidebar_leads_to_the_update()
    {
        app.Updates.Newer = "9.1.0"; var vm = app.Open();
        var window = new MainWindow { Width = 1120, Height = 700, DataContext = vm }; window.Show(); Dispatcher.UIThread.RunJobs();
        Button? Named(string name) => window.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.Name == name && b.IsEffectivelyVisible);
        Assert.NotNull(window.Icon);
        Named("NewVersionButton")!.Command!.Execute(null); Dispatcher.UIThread.RunJobs();
        Assert.Equal("settings", vm.CurrentPage);
        Assert.NotNull(Named("InstallUpdateButton"));
        Shot.Save(window, "update");
    }
}
