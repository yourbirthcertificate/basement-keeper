using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

public class DoodleTests
{
    [AvaloniaFact]
    public void Every_doodle_draws_something()
    {
        var sheet = new WrapPanel { Background = new SolidColorBrush(Color.Parse("#cdb78f")) };
        foreach (var kind in Doodle.Kinds)
            sheet.Children.Add(new Doodle { Kind = kind, Width = 150, Height = 150, Margin = new(15), Ink = new SolidColorBrush(Color.Parse("#25160f")) });
        var window = new Window { Width = 900, Height = 560, Content = sheet };
        window.Show();
        using var frame = Shot.Save(window, "doodles").Lock();
        Assert.NotEmpty(Doodle.Kinds);
        Assert.All(sheet.Children, d =>
        {
            var dark = 0;
            for (var y = (int)d.Bounds.Top; y < d.Bounds.Bottom; y++)
                for (var x = (int)d.Bounds.Left; x < d.Bounds.Right; x++)
                    if (System.Runtime.InteropServices.Marshal.ReadByte(frame.Address + y * frame.RowBytes + x * 4) < 100) dark++;
            Assert.True(dark > 300, $"{((Doodle)d).Kind}: {dark} dark pixels");
        });
    }
}
