using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class PaperPanelTests
{
    [Fact]
    public void Same_seed_gives_the_same_outline()
    {
        var size = new Size(600, 400);
        Assert.NotEmpty(PaperPanel.Outline(size, 7));
        Assert.Equal(PaperPanel.Outline(size, 7), PaperPanel.Outline(size, 7));
        Assert.NotEqual(PaperPanel.Outline(size, 7), PaperPanel.Outline(size, 8));
    }

    [Theory]
    [InlineData(1000, 700)]
    [InlineData(290, 480)]
    [InlineData(30, 12)]
    public void Outline_stays_inside_the_bounds(double width, double height)
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var outline = PaperPanel.Outline(new Size(width, height), seed);
            Assert.NotEmpty(outline);
            Assert.All(outline, p => Assert.True(
                p.X >= 0 && p.Y >= 0 && p.X <= width && p.Y <= height, $"seed {seed}: {p}"));
        }
    }

    [AvaloniaFact]
    public void Child_gets_the_whole_area_inside_the_padding()
    {
        var child = new Border();
        var paper = new PaperPanel { Seed = 3, Padding = new Thickness(20), Child = child };
        var window = new Window { Width = 400, Height = 300, Content = paper };
        window.Show();
        Assert.Equal(new Rect(20, 20, 360, 260), child.Bounds);
        window.Width = 500;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new Rect(20, 20, 460, 260), child.Bounds);
    }
}
