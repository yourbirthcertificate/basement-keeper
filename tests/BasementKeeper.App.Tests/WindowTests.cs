using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BasementKeeper.App.Controls;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App.Tests;

public sealed class WindowTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    (MainWindow Window, MainViewModel Vm) Show(int width = 1280, int height = 800)
    {
        var vm = app.Open();
        var window = new MainWindow { Width = width, Height = height, DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, vm);
    }

    static T[] All<T>(Visual root) where T : Visual => [.. root.GetVisualDescendants().OfType<T>().Where(v => v.IsEffectivelyVisible)];
    static void Press(MainWindow window, PhysicalKey key) { window.KeyPressQwerty(key, RawInputModifiers.None); window.KeyReleaseQwerty(key, RawInputModifiers.None); Dispatcher.UIThread.RunJobs(); }
    static void Click(MainWindow window, Visual target)
    {
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left); window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    void AddTypicalMods()
    {
        for (var i = 0; i < 30; i++) app.Game.AddMod($"mod{i:00}_{i}", $"Mod number {i:00}", $"{1000 + i}", enabled: i % 3 != 0);
        app.Game.AddMod("ipecac_1", "IPECAC Community Mod", "1925867065"); app.Game.AddMod("pog_2", "!POG for Good Items", "2490515687");
        app.WriteLog("2027-01-01 12:48:01", "ipecac_1", "pog_2", "pog_2");
    }

    [AvaloniaFact]
    public void Clicking_a_heart_changes_the_mod()
    {
        app.Game.AddMod("a");
        var (window, _) = Show();
        Click(window, All<HeartSwitch>(window)[0]);
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.False(All<HeartSwitch>(window)[0].IsChecked);
    }

    [AvaloniaFact]
    public void Heart_stays_as_it_was_when_Isaac_is_running()
    {
        app.Game.AddMod("a");
        var (window, vm) = Show();
        app.Isaac.Running = true;
        Click(window, All<HeartSwitch>(window)[0]);
        Assert.True(All<HeartSwitch>(window)[0].IsChecked);
        Assert.Contains(All<TextBlock>(window), t => t.Text == "Close Isaac first. Nothing was changed.");
        app.Isaac.Running = false;
        Click(window, All<HeartSwitch>(window)[0]);
        Assert.False(app.Game.Mod("a").Enabled);
    }

    [AvaloniaFact]
    public void Arrow_keys_pick_a_mod_and_space_switches_it()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var (window, vm) = Show();
        window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "OnList").ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("b", vm.ModsPage.Selected!.Name);
        Press(window, PhysicalKey.Space);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.False(app.Game.Mod("b").Enabled);
        Assert.Equal("a", vm.ModsPage.Selected!.Name);   // the list goes on with the mod that is left
        Press(window, PhysicalKey.Space);   // focus is still in the list
        Assert.False(app.Game.Mod("a").Enabled);
    }

    static Point At(MainWindow window, string name) { var c = All<ListBoxItem>(window).Single(i => (i.DataContext as ModRow)?.Name == name); return c.TranslatePoint(new Point(120, 10), window)!.Value; }
    static void Drag(MainWindow window, Point from, Point to)
    {
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + new Vector(0, 9)); window.MouseMove(to); Dispatcher.UIThread.RunJobs();
        window.MouseUp(to, MouseButton.Left); Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Dragging_reorders_and_switches()
    {
        foreach (var f in new[] { "a", "b", "c" }) app.Game.AddMod(f);
        app.Game.AddMod("x", enabled: false);
        var (window, vm) = Show();
        Drag(window, At(window, "c"), At(window, "a"));
        Assert.Equal(["c", "a", "b"], vm.ModsPage.On.Select(r => r.Name));
        Drag(window, At(window, "x"), At(window, "b"));
        Assert.Equal(["c", "a", "x", "b"], vm.ModsPage.On.Select(r => r.Name));
        Drag(window, At(window, "a"), At(window, "x").WithX(900));
        Assert.False(app.Game.Mod("a").Enabled);
        Click(window, All<Button>(window).Single(b => b.Name == "ReviewButton"));
        Shot.Save(window, "review");
        Click(window, All<Button>(window).Single(b => b.Name == "SaveOrderButton"));
        Assert.False(vm.ModsPage.OrderChanged);
        Assert.Equal("001 c", app.Game.Mod("c").Name);
    }

    [AvaloniaFact]
    public void Plain_click_never_moves_a_mod()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var (window, vm) = Show();
        var at = At(window, "b");
        window.MouseDown(at, MouseButton.Left); window.MouseMove(at + new Vector(2, 3)); window.MouseUp(at, MouseButton.Left);
        window.MouseMove(At(window, "a")); Dispatcher.UIThread.RunJobs();
        Assert.Equal("b", vm.ModsPage.Selected!.Name);
        Assert.False(vm.ModsPage.OrderChanged);
    }

    [AvaloniaFact]
    public void Double_click_on_a_heart_never_hits_the_next_mod()
    {
        foreach (var f in new[] { "a", "b", "c" }) app.Game.AddMod(f);
        var (window, _) = Show();
        var heart = All<HeartSwitch>(window).First(h => (h.DataContext as ModRow)?.Name == "a");
        var at = heart.TranslatePoint(new Point(21, 20), window)!.Value;
        for (var i = 0; i < 2; i++) { window.MouseDown(at, MouseButton.Left); window.MouseUp(at, MouseButton.Left); Dispatcher.UIThread.RunJobs(); }
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.True(app.Game.Mod("b").Enabled);
    }

    [AvaloniaFact]
    public void Alt_and_arrows_change_the_order()
    {
        foreach (var f in new[] { "a", "b", "c" }) app.Game.AddMod(f);
        var (window, vm) = Show();
        window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "OnList").ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        for (var i = 0; i < 2; i++) { window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Alt); window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Alt); Dispatcher.UIThread.RunJobs(); }
        Assert.Equal(["b", "c", "a"], vm.ModsPage.On.Select(r => r.Name));
        Assert.Equal("a", vm.ModsPage.Selected!.Name);
    }

    [AvaloniaFact]
    public void Window_has_its_own_frame_buttons()
    {
        var (window, _) = Show();
        Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
        Click(window, All<Button>(window).Single(b => b.Name == "MaximizeButton"));
        Assert.Equal(WindowState.Maximized, window.WindowState);
        Click(window, All<Button>(window).Single(b => b.Name == "MaximizeButton"));
        Assert.Equal(WindowState.Normal, window.WindowState);
        var closed = false; window.Closed += (_, _) => closed = true;
        Click(window, All<Button>(window).Single(b => b.Name == "CloseButton"));
        Assert.True(closed);
    }

    [AvaloniaFact]
    public void Thousand_mods_create_fewer_than_60_row_controls()
    {
        for (var i = 0; i < 1000; i++) app.Game.AddMod($"m{i:0000}", lua: false);
        var (window, _) = Show();
        Assert.InRange(window.GetVisualDescendants().OfType<HeartSwitch>().Count(), 5, 59);
    }

    [AvaloniaFact]
    public void Each_row_tells_screen_readers_its_name_and_state()
    {
        app.Game.AddMod("a", "Apple", enabled: false);
        var (window, _) = Show();
        var row = All<ListBoxItem>(window).First(i => i.DataContext is ModRow);
        Assert.Equal("Apple, off", ControlAutomationPeer.CreatePeerForElement(row).GetName());
    }

    [AvaloniaFact]
    public void Undo_button_puts_the_mod_back()
    {
        app.Game.AddMod("a");
        var (window, vm) = Show();
        vm.ModsPage.Visible[0].Enabled = false;
        Dispatcher.UIThread.RunJobs();
        Click(window, All<Button>(window).Single(b => b.Name == "UndoButton"));
        Assert.True(app.Game.Mod("a").Enabled);
    }

    [AvaloniaFact]
    public void Refused_profile_switch_shows_the_old_name()
    {
        app.Game.AddMod("a");
        var vm0 = app.Open();
        vm0.ModsPage.NewProfileName = "On"; vm0.ModsPage.SaveAsNewCommand.Execute(null);
        vm0.ModsPage.Visible[0].Enabled = false;
        vm0.ModsPage.NewProfileName = "Off"; vm0.ModsPage.SaveAsNewCommand.Execute(null);
        var (window, _) = Show();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Name == "ProfileBox");
        Assert.Equal("Off", box.SelectedItem);
        app.Isaac.Running = true;
        box.SelectedItem = "On";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Off", box.SelectedItem);
        app.Isaac.Running = false;
        box.SelectedItem = "On";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("On", box.SelectedItem);
        Assert.True(app.Game.Mod("a").Enabled);
    }

    [AvaloniaFact]
    public void Saving_or_refreshing_profiles_never_switches_mods()
    {
        app.Game.AddMod("a");
        var (window, vm) = Show();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Name == "ProfileBox");
        vm.ModsPage.NewProfileName = "With a"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        vm.ModsPage.NewProfileName = "Bare"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.Refresh();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Bare", box.SelectedItem);
        Assert.False(app.Game.Mod("a").Enabled);
        vm.ModsPage.DeleteProfileCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(box.SelectedItem);
        Assert.False(app.Game.Mod("a").Enabled);
        vm.UndoCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Bare", box.SelectedItem);
        Assert.False(app.Game.Mod("a").Enabled);
    }

    [AvaloniaFact]
    public void Sidebar_lists_only_finished_pages_and_counts_problems()
    {
        AddTypicalMods();
        var (window, vm) = Show();
        var nav = All<RoomNav>(window).Single();
        Assert.Equal(["Mods", "Workshop", "Diagnose, 2 problems", "Backups", "REPENTOGON", "Settings"], nav.Items.Cast<RoomItem>().Select(i => i.AccessibleName));
        nav.SelectedKey = "diagnose";
        Assert.Equal("diagnose", vm.CurrentPage);
        vm.DiagnosePage.TurnOffCommand.Execute(vm.DiagnosePage.Findings[0]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("diagnose", vm.CurrentPage);   // updating the count must not change the page
        Assert.Equal("Diagnose, 1 problem", ((RoomItem)nav.Items[2]!).AccessibleName);
    }

    [AvaloniaFact]
    public void Without_a_game_the_window_asks_for_the_folder()
    {
        app.Installed = false;
        var (window, _) = Show();
        Assert.Contains(All<Button>(window), b => b.Name == "ChooseGameButton");
        Assert.Empty(All<HeartSwitch>(window));
        Shot.Save(window, "no-game");
    }

    [AvaloniaTheory]
    [InlineData(1280, 800)]
    [InlineData(1120, 700)]
    public void Every_page_renders(int width, int height)
    {
        AddTypicalMods(); app.AddSave("11");
        app.Steam.Titles.AddRange(Enumerable.Range(0, 60).Select(i => i == 1 ? "A mod with a name that is so long that it can never fit on two lines of a small card" : $"Mod {i}")); app.Steam.Subscribed.Add("Mod 2");
        app.AddRepentogonData(); File.WriteAllText(Path.Combine(app.Game.Paths.DocsDir, "Repentogon", "options.ini"), "[VanillaTweaks]\n"); File.WriteAllText(Path.Combine(app.Game.Paths.DocsDir, "..", "repentogon_launcher.ini"), "[Repentogon]\n");
        var (window, vm) = Show(width, height);
        vm.RepentogonPage.LauncherOptions.Single(o => o.Option.Key == "LuaDebug").FlipCommand.Execute(null);
        vm.ModsPage.NewProfileName = "Main run"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[5].Enabled = false;
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        vm.Notice = new Notice("Mod number 03 is off", () => { });
        foreach (var (page, heading) in new[] { ("mods", "Mods"), ("diagnose", "Diagnose"), ("backups", "Backups"), ("workshop", "Workshop"), ("repentogon", "REPENTOGON"), ("settings", "Settings") })
        {
            vm.CurrentPage = page;
            Dispatcher.UIThread.RunJobs();
            Shot.Save(window, $"{page}-{width}");
            Assert.Equal(heading, Assert.Single(All<TextBlock>(window), t => t.Classes.Contains("h1")).Text);
            if (page == "mods")
            {
                Rect Place(string name) { var c = window.GetVisualDescendants().OfType<Control>().Single(v => v.Name == name); return new Rect(c.TranslatePoint(default, window)!.Value, c.Bounds.Size); }
                Assert.True(Place("PageTitle").Right < Place("ProfileBox").Left, "The title runs into the profile box");
                Assert.False(Place("NoticeBar").Intersects(Place("ModDetails")), "The notice covers the mod's buttons");
            }
            foreach (var button in All<Button>(window))
            {
                if (button.FindAncestorOfType<ScrollViewer>() is not null) continue;
                var end = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
                Assert.True(end.X <= width && end.Y <= height, $"{button.Name ?? button.Content} is cut off on {page}");
            }
        }
    }

    [AvaloniaFact]
    public void Only_a_choice_from_the_open_list_switches_profile()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var (window, vm) = Show();
        vm.ModsPage.NewProfileName = "1 both"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        vm.ModsPage.NewProfileName = "2 only b"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Name == "ProfileBox");
        box.Focus(NavigationMethod.Tab);
        window.MouseWheel(box.TranslatePoint(new Point(20, 10), window)!.Value, new Vector(0, 1));
        window.KeyTextInput("1");
        Dispatcher.UIThread.RunJobs();
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.Equal("2 only b", box.SelectedItem);
        Press(window, PhysicalKey.ArrowUp);
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.True(box.IsDropDownOpen);
        Press(window, PhysicalKey.ArrowUp);
        Press(window, PhysicalKey.Enter);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.Equal("1 both", box.SelectedItem);
    }

    [AvaloniaFact]
    public void Game_folder_can_be_changed_later()
    {
        var (window, vm) = Show();
        vm.CurrentPage = "settings"; Dispatcher.UIThread.RunJobs();
        Click(window, All<Button>(window).Single(b => b.Name == "ChangeGameButton"));
        Assert.Equal(1, app.Dialogs.Asked);
    }

    [AvaloniaFact]
    public void New_pages_work_with_mouse_and_keyboard()
    {
        AddTypicalMods(); app.Steam.Titles.AddRange(["Apple", "Berry"]);
        var (window, vm) = Show();
        vm.CurrentPage = "workshop"; Dispatcher.UIThread.RunJobs();
        All<TextBox>(window).Single(b => b.Name == "SearchBox").Focus();
        window.KeyTextInput("berry"); Press(window, PhysicalKey.Enter);
        Assert.Equal("Berry", Assert.Single(vm.WorkshopPage.Cards).Title);
        Click(window, All<Button>(window).Single(b => b.Content as string == "Subscribe"));
        Assert.Contains("Berry", app.Steam.Subscribed);

        vm.CurrentPage = "settings"; Dispatcher.UIThread.RunJobs();
        Click(window, All<HeartSwitch>(window).Single(h => h.Label == "Back up my saves first"));
        Assert.False(vm.SettingsPage.BackUpOnPlay);
        Assert.False(All<HeartSwitch>(window).Single(h => h.Label == "Back up my saves first").IsChecked);

        vm.CurrentPage = "diagnose"; Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(All<SelectableTextBlock>(window), t => t.Text!.Contains("boom"));
        Click(window, All<Avalonia.Controls.Primitives.ToggleButton>(window).First(b => b.Name == "ShowLine"));
        Assert.Contains(All<SelectableTextBlock>(window), t => t.Text!.Contains("boom"));
        var start = All<Button>(window).Single(b => b.Name == "StartCrashFinder");
        start.BringIntoView(); Dispatcher.UIThread.RunJobs();
        Click(window, start);
        Assert.True(vm.DiagnosePage.Crash.IsTesting);
        foreach (var scroll in All<ScrollViewer>(window)) scroll.ScrollToEnd();
        vm.Notice = null; Dispatcher.UIThread.RunJobs();
        Shot.Save(window, "crash-finder");
    }

    Button Named(MainWindow window, string name) => All<Button>(window).Single(b => b.Name == name);

    [AvaloniaTheory]
    [InlineData(1280, 800)]
    [InlineData(1120, 700)]
    public void The_warning_about_a_run_blocks_everything_else_and_Escape_cancels(int width, int height)
    {
        AddTypicalMods(); app.AddLauncher(); app.AddSave("11");
        File.WriteAllText(Path.Combine(app.Game.Paths.SteamDir!, "userdata", "11", "250900", "remote", "rep+gamestate1.dat"), "run");
        var (window, vm) = Show(width, height);
        foreach (var mod in vm.Mods.Where(m => m.Enabled).Take(8).ToList()) vm.SetEnabled(mod, false);
        Click(window, Named(window, "PlayButton"));
        Assert.NotNull(vm.RunWarning); Assert.Empty(app.Started);
        Shot.Save(window, $"run-warning-{width}");
        Assert.True(Named(window, "PutModsBackButton").IsFocused);
        Assert.False(Named(window, "PlayButton").IsEffectivelyEnabled);
        Assert.False(All<HeartSwitch>(window)[0].IsEffectivelyEnabled);
        Press(window, PhysicalKey.Escape);
        Assert.Null(vm.RunWarning);
        Assert.True(Named(window, "PlayButton").IsEffectivelyEnabled);
        Click(window, Named(window, "PlayButton")); Click(window, Named(window, "PutModsBackButton"));
        Assert.Null(vm.RunWarning); Assert.Empty(app.Started);
        Assert.Equal(22, vm.Mods.Count(m => m.Enabled));
    }

    [AvaloniaFact]
    public void Restoring_asks_first_and_offers_only_the_run()
    {
        app.Game.AddMod("a"); app.AddSave("11"); var run = Path.Combine(app.Game.Paths.SteamDir!, "userdata", "11", "250900", "remote", "rep+gamestate1.dat");
        File.WriteAllText(run, "run");
        var (window, vm) = Show();
        vm.BackupsPage.BackUpNowCommand.Execute(null); File.Delete(run);
        vm.CurrentPage = "backups"; vm.Notice = null; Dispatcher.UIThread.RunJobs();
        Click(window, All<Button>(window).Single(b => b.Content as string == "Restore"));
        Assert.False(File.Exists(run));
        Shot.Save(window, "restore");
        Click(window, Named(window, "RestoreRunButton"));
        Assert.Equal("run", File.ReadAllText(run));
        Assert.DoesNotContain(All<Button>(window), b => b.Name == "RestoreRunButton");
    }

    [AvaloniaFact]
    public void Without_the_launcher_the_page_offers_to_get_it()
    {
        var (window, vm) = Show();
        vm.CurrentPage = "repentogon"; Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(All<Button>(window), b => b.Name is "OpenLauncherButton" or "UpdateButton");
        Click(window, Named(window, "FindLauncherButton"));
        Shot.Save(window, "launcher-offer");
        Assert.False(vm.RepentogonPage.HasLauncher);
        Click(window, Named(window, "DownloadLauncherButton"));
        Assert.True(vm.RepentogonPage.HasLauncher);
        Assert.Contains(All<Button>(window), b => b.Name == "UpdateButton");
    }

    [AvaloniaFact]
    public async Task Progress_shows_by_the_Play_button_and_Play_waits()
    {
        app.AddLauncher();
        var (window, vm) = Show();
        Click(window, Named(window, "PlayButton"));
        await vm.PlayCommand.ExecutionTask!;   // it closes Steam's helper on another thread first
        app.Launcher.Running = true; app.LauncherSays("[MODUPDATER] Found 2 subscribed items."); vm.CheckGame(); Dispatcher.UIThread.RunJobs();
        Assert.Contains(All<TextBlock>(window), t => t.Text == "Updating mods");
        Assert.False(Named(window, "PlayButton").IsEffectivelyEnabled);
        Shot.Save(window, "launching");
        app.Launcher.Running = false; app.Isaac.Running = true; vm.CheckGame(); app.Isaac.Running = false; vm.CheckGame(); Dispatcher.UIThread.RunJobs();
        Assert.True(Named(window, "PlayButton").IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public void Memory_changes_only_by_choosing_and_goes_back_if_refused()
    {
        app.AddLauncher(); var ini = Path.Combine(app.Game.Paths.DocsDir, "..", "repentogon_launcher.ini");
        File.WriteAllText(ini, "[Vanilla]\nLuaHeapSize = 1024M\n");
        var (window, vm) = Show();
        vm.CurrentPage = "repentogon"; Dispatcher.UIThread.RunJobs();
        var box = All<ComboBox>(window).Single(b => b.Name == "LuaMemoryBox");
        void PickNext() { box.BringIntoView(); box.Focus(); Press(window, PhysicalKey.ArrowDown); Press(window, PhysicalKey.ArrowDown); Press(window, PhysicalKey.Enter); }
        app.Launcher.Running = true; PickNext();
        Assert.Contains("1024M", File.ReadAllText(ini)); Assert.Equal(vm.RepentogonPage.LuaMemory, box.SelectedItem);
        app.Launcher.Running = false; PickNext();
        Assert.Contains("2048M", File.ReadAllText(ini)); Assert.Equal(vm.RepentogonPage.LuaMemory, box.SelectedItem);
        vm.Notice = null; foreach (var scroll in All<ScrollViewer>(window)) scroll.ScrollToEnd(); Dispatcher.UIThread.RunJobs();
        Shot.Save(window, "launcher-options");
    }
}
