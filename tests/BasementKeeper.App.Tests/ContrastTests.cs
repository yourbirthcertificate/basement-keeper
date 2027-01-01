using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class ContrastTests
{
    /// <summary>WCAG AA for normal text. The stains darken the paper, so this looks at the darkest spot that can have text on it.</summary>
    [AvaloniaTheory]
    [InlineData(1030, 735, 0, false, 26, 20)]
    [InlineData(270, 430, 7, true, 18, 18)]
    [InlineData(720, 400, 21, true, 28, 24)]
    [InlineData(560, 210, 0, false, 30, 24)]
    public void Text_stays_readable_on_the_darkest_stain(int width, int height, int seed, bool note, int across, int down)
    {
        var paper = new PaperPanel { Seed = seed };
        if (note) paper.Classes.Add("note");
        var window = new Window { Width = width, Height = height, Content = paper };
        window.Show();
        var darkest = Darkest(Shot.Save(window, $"contrast-{width}"), across, down);

        var host = new StackPanel();
        foreach (var style in new[] { "soft", "line", "line note", "line bad", "name off" })
        {
            var text = new TextBlock { Text = style };
            text.Classes.AddRange(style.Split(' '));
            host.Children.Add(text);
        }
        paper.Child = host;
        window.UpdateLayout();
        Assert.All(host.Children.Cast<TextBlock>(), t =>
        {
            var c = ((ISolidColorBrush)t.Foreground!).Color;
            var ratio = (darkest + 0.05) / (Luminance(c.R, c.G, c.B) + 0.05);
            Assert.True(ratio >= 4.5, $"{t.Text} {c}: {ratio:0.00}");
        });
    }

    /// <summary>Doodles stay off the stains, but a page's text can run over them.</summary>
    [AvaloniaTheory]
    [InlineData("InkSoft")]
    [InlineData("BloodText")]
    [InlineData("SoulText")]
    public void Text_stays_readable_on_a_doodle_line(string text)
    {
        static Color Of(string key) => ((ISolidColorBrush)Avalonia.Application.Current!.FindResource(key)!).Color;
        var (paper, pencil, c) = (Of("Paper"), Of("Pencil"), Of(text));
        byte Over(byte under, byte over) => (byte)(under + (over - under) * pencil.A / 255);
        var line = Luminance(Over(paper.R, pencil.R), Over(paper.G, pencil.G), Over(paper.B, pencil.B));
        var ratio = (line + 0.05) / (Luminance(c.R, c.G, c.B) + 0.05);
        Assert.True(ratio >= 4.5, $"{text}: {ratio:0.00}");
    }

    /// <summary>The luminance of the darkest 12 by 12 patch inside the padding. The median of each patch ignores the paper fibres.</summary>
    static double Darkest(Avalonia.Media.Imaging.WriteableBitmap frame, int across, int down)
    {
        using var data = frame.Lock();
        var darkest = 1.0;
        for (var y = down; y + 12 <= data.Size.Height - down; y += 12)
            for (var x = across; x + 12 <= data.Size.Width - across; x += 12)
            {
                var patch = new List<double>();
                for (var i = 0; i < 144; i += 5)
                {
                    var at = data.Address + (y + i / 12) * data.RowBytes + (x + i % 12) * 4;
                    patch.Add(Luminance(Marshal.ReadByte(at), Marshal.ReadByte(at, 1), Marshal.ReadByte(at, 2)));
                }
                patch.Sort();
                darkest = Math.Min(darkest, patch[patch.Count / 2]);
            }
        return darkest;
    }

    static double Luminance(byte r, byte g, byte b)
    {
        static double Linear(byte v) => v / 255.0 is var c && c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }
}
