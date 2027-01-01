using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace BasementKeeper.App.Tests;

public class LookTests
{
    [AvaloniaTheory]
    [InlineData("HeadFontRegular", "Londrina Solid", FontWeight.Regular)]
    [InlineData("HeadFontBlack", "Londrina Solid", FontWeight.Black)]
    [InlineData("BodyFont", "Atkinson Hyperlegible", FontWeight.Regular)]
    [InlineData("BodyFont", "Atkinson Hyperlegible", FontWeight.Bold)]
    public void Shipped_font_loads(string key, string name, FontWeight weight)
    {
        Assert.True(Application.Current!.TryGetResource(key, ThemeVariant.Light, out var found));
        var family = Assert.IsType<FontFamily>(found);
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(family, weight: weight), out var face));
        Assert.StartsWith(name, face.FamilyName);
        Assert.Equal(weight, face.Weight);
        Assert.Equal(FontSimulations.None, face.FontSimulations);
    }

    [AvaloniaTheory]
    [InlineData(1280, 800)]
    [InlineData(1024, 700)]
    public void Gallery_renders(int width, int height)
    {
        var window = new GalleryWindow { Width = width, Height = height };
        window.Show();
        Assert.Equal(new Size(1024, 700), new Size(window.MinWidth, window.MinHeight));
        var frame = Shot.Save(window, $"gallery-{width}x{height}");
        Assert.Equal(new PixelSize(width, height), frame.PixelSize);
        AssertNoBrightBlue(frame);
    }

    [AvaloniaFact]
    public void Open_dropdown_has_no_default_blue()
    {
        var window = new GalleryWindow { Width = 1280, Height = 800 };
        window.Show();
        var box = window.GetVisualDescendants().OfType<ComboBox>().First(b => b.IsEnabled && b.Name == "PaperBox");
        box.Focus(NavigationMethod.Tab);
        box.IsDropDownOpen = true;
        AssertNoBrightBlue(Shot.Save(window, "dropdown-open"));
    }

    [AvaloniaFact]
    public void Keyboard_focus_is_visible_without_default_blue()
    {
        var window = new GalleryWindow { Width = 1280, Height = 800 };
        window.Show();
        var before = Pixels(Shot.Save(window, "focus-none"));
        for (var i = 1; i <= 14; i++)
        {
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            var frame = Shot.Save(window, $"focus-{i}");
            // More than a caret or a stray pixel: a 3 pixel ring around the smallest control changes over 300.
            var now = Pixels(frame);
            var changed = Enumerable.Range(0, now.Length / 4).Count(p => !now.AsSpan(p * 4, 4).SequenceEqual(before.AsSpan(p * 4, 4)));
            Assert.True(changed > 300, $"Tab stop {i} changed only {changed} pixels.");
            AssertNoBrightBlue(frame);
        }
    }

    private static byte[] Pixels(WriteableBitmap frame)
    {
        using var data = frame.Lock();
        var bytes = new byte[data.RowBytes * data.Size.Height];
        Marshal.Copy(data.Address, bytes, 0, bytes.Length);
        return bytes;
    }

    // Soul blue has 26 more blue than green. Fluent's accents have 90 or more.
    // Smoothed text has single blue pixels at its edges, so only a run of four counts.
    private static void AssertNoBrightBlue(WriteableBitmap frame)
    {
        Assert.Equal(Avalonia.Platform.PixelFormat.Rgba8888, frame.Format);
        var bytes = Pixels(frame);
        var run = 0;
        for (var i = 0; i < bytes.Length; i += 4)
        {
            run = bytes[i + 2] > bytes[i + 1] + 45 && bytes[i + 2] > bytes[i] + 45 ? run + 1 : 0;
            if (run == 4)
                Assert.Fail($"Blue area {bytes[i]},{bytes[i + 1]},{bytes[i + 2]} at pixel {i / 4}.");
        }
    }
}
