using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class RoomNavTests
{
    private static RoomItem[] Rooms(int problems) =>
    [
        new("mods", "Mods", Icons.Mods, 0),
        new("diagnose", "Diagnose", Icons.Diagnose, problems),
        new("backups", "Backups", Icons.Backups, 0),
    ];

    private static (Window Window, RoomNav Nav) Show(int problems = 2)
    {
        var nav = new RoomNav { SelectedKey = "mods", ItemsSource = Rooms(problems) };
        var window = new Window { Width = 240, Height = 300, Content = nav };
        window.Show();
        return (window, nav);
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
    }

    [AvaloniaFact]
    public void Arrow_keys_change_the_selected_key()
    {
        var (window, nav) = Show();
        Assert.Equal(0, nav.SelectedIndex);
        nav.ContainerFromIndex(0)!.Focus();

        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("diagnose", nav.SelectedKey);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal("backups", nav.SelectedKey);
        Press(window, PhysicalKey.ArrowUp);
        Assert.Equal("diagnose", nav.SelectedKey);
    }

    [AvaloniaFact]
    public void Setting_the_key_selects_the_room()
    {
        var (_, nav) = Show();
        nav.SelectedKey = "backups";
        Assert.Equal(2, nav.SelectedIndex);
    }

    [AvaloniaFact]
    public void New_counts_keep_the_selected_room()
    {
        var (_, nav) = Show();
        nav.SelectedKey = "backups";
        nav.ItemsSource = Rooms(5);
        Assert.Equal("backups", nav.SelectedKey);
        Assert.Equal(2, nav.SelectedIndex);
    }

    [AvaloniaFact]
    public void Ctrl_click_cannot_leave_no_room_selected()
    {
        var (window, nav) = Show();
        var spot = new Avalonia.Point(40, 20);
        window.MouseDown(spot, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(spot, MouseButton.Left, RawInputModifiers.Control);
        Assert.Equal("mods", nav.SelectedKey);
        Assert.Equal(0, nav.SelectedIndex);
    }

    [AvaloniaTheory]
    [InlineData(0, "Diagnose")]
    [InlineData(1, "Diagnose, 1 problem")]
    [InlineData(2, "Diagnose, 2 problems")]
    public void Accessible_name_contains_the_count(int problems, string expected)
    {
        var (_, nav) = Show(problems);
        var peer = ControlAutomationPeer.CreatePeerForElement(nav.ContainerFromIndex(1)!);
        Assert.Equal(expected, peer.GetName());
    }
}
