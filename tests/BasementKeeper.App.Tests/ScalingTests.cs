using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class ScalingTests
{
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Paper_shows_all_four_edges_at_any_display_scale(double scale)
    {
        var window = new Window { Width = 400, Height = 300, Background = Brushes.Blue, Content = new PaperPanel { Fill = Brushes.Red, Edge = Brushes.Lime, EdgeThickness = 6 } };
        window.Show();
        window.SetRenderScaling(scale);
        var frame = Shot.Save(window, $"scale-{scale}");
        Assert.Equal((int)(400 * scale), frame.PixelSize.Width);
        using var data = frame.Lock();
        var (w, h) = (data.Size.Width, data.Size.Height);
        bool InkOn(int x0, int y0, int dx, int dy) => Enumerable.Range(0, (int)(25 * scale)).Any(i =>
        {
            var at = data.Address + (y0 + dy * i) * data.RowBytes + (x0 + dx * i) * 4;
            var (r, g, b) = (System.Runtime.InteropServices.Marshal.ReadByte(at), System.Runtime.InteropServices.Marshal.ReadByte(at, 1), System.Runtime.InteropServices.Marshal.ReadByte(at, 2));
            return g > 150 && r < 120 && b < 120;
        });
        Assert.True(InkOn(0, h / 2, 1, 0), "left"); Assert.True(InkOn(w / 2, 0, 0, 1), "top");
        Assert.True(InkOn(w - 1, h / 2, -1, 0), "right"); Assert.True(InkOn(w / 2, h - 1, 0, -1), "bottom");
    }
}
