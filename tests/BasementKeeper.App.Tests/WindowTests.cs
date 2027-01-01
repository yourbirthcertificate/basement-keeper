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
        window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "ModList").ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("b", vm.ModsPage.Selected!.Name);
        Press(window, PhysicalKey.Space);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.False(app.Game.Mod("b").Enabled);
        Press(window, PhysicalKey.ArrowUp);   // focus is still in the list
        Assert.Equal("a", vm.ModsPage.Selected!.Name);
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
    public void Filter_chips_act_as_one_choice()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b", enabled: false);
        var (window, vm) = Show();
        var chips = All<Avalonia.Controls.Primitives.ToggleButton>(window).Where(b => b.Classes.Contains("chip")).ToArray();
        Click(window, chips[1]);
        Assert.Equal([false, true, false, false], chips.Select(c => c.IsChecked == true));
        Click(window, chips[1]);   // clicking the chosen one again keeps it
        Assert.Equal([false, true, false, false], chips.Select(c => c.IsChecked == true));
        Assert.Single(vm.ModsPage.Visible);
    }

    [AvaloniaFact]
    public void Sidebar_lists_only_finished_pages_and_counts_problems()
    {
        AddTypicalMods();
        var (window, vm) = Show();
        var nav = All<RoomNav>(window).Single();
        Assert.Equal(["Mods", "Diagnose, 2 problems", "Backups"], nav.Items.Cast<RoomItem>().Select(i => i.AccessibleName));
        nav.SelectedKey = "diagnose";
        Assert.Equal("diagnose", vm.CurrentPage);
        vm.DiagnosePage.TurnOffCommand.Execute(vm.DiagnosePage.Findings[0]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("diagnose", vm.CurrentPage);   // updating the count must not change the page
        Assert.Equal("Diagnose, 1 problem", ((RoomItem)nav.Items[1]!).AccessibleName);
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
    [InlineData(1024, 700)]
    public void Every_page_renders(int width, int height)
    {
        AddTypicalMods(); app.AddSave("11");
        var (window, vm) = Show(width, height);
        vm.ModsPage.NewProfileName = "Main run"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[5].Enabled = false;
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        vm.Notice = new Notice("Mod number 03 is off", () => { });
        foreach (var (page, heading) in new[] { ("mods", "Mods"), ("diagnose", "Diagnose"), ("backups", "Backups") })
        {
            vm.CurrentPage = page;
            Dispatcher.UIThread.RunJobs();
            Shot.Save(window, $"{page}-{width}");
            Assert.Equal(heading, Assert.Single(All<TextBlock>(window), t => t.Classes.Contains("h1")).Text);
            if (page == "mods")
            {
                Rect Place(string name) { var c = window.GetVisualDescendants().OfType<Control>().Single(v => v.Name == name); return new Rect(c.TranslatePoint(default, window)!.Value, c.Bounds.Size); }
                Assert.True(Place("CountText").Right < Place("ProfileBox").Left, "The count runs into the profile box");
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
        var (window, _) = Show();
        Click(window, All<Button>(window).Single(b => b.Name == "ChangeGameButton"));
        Assert.Equal(1, app.Dialogs.Asked);
    }
}
