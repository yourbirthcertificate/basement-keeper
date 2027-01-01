using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class HeartSwitchTests
{
    private static (Window Window, HeartSwitch Heart) Show()
    {
        var heart = new HeartSwitch { Label = "Better Basement" };
        var window = new Window { Width = 200, Height = 120, Content = new Panel { Children = { heart } } };
        window.Show();
        return (window, heart);
    }

    [AvaloniaFact]
    public void Space_toggles_and_toggle_state_is_exposed()
    {
        var (window, heart) = Show();
        heart.Focus();
        var peer = ControlAutomationPeer.CreatePeerForElement(heart);
        var toggle = Assert.IsAssignableFrom<IToggleProvider>(peer);
        Assert.Equal(ToggleState.Off, toggle.ToggleState);

        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

        Assert.True(heart.IsChecked);
        Assert.Equal(ToggleState.On, toggle.ToggleState);
        Assert.Equal("Better Basement", peer.GetName());
    }

    [AvaloniaTheory]
    [InlineData(1, 1)]
    [InlineData(39, 39)]
    public void Whole_hit_area_is_clickable(double x, double y)
    {
        var (window, heart) = Show();
        heart.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        heart.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        window.UpdateLayout();
        Assert.True(heart.Bounds.Width >= 40 && heart.Bounds.Height >= 40, heart.Bounds.ToString());

        window.MouseDown(new(x, y), MouseButton.Left);
        window.MouseUp(new(x, y), MouseButton.Left);

        Assert.True(heart.IsChecked);
    }
}
