using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace BasementKeeper.App.Controls;

/// <summary>A mod's own picture, loaded in the background. Shows its first letter until then, or if there is none.</summary>
public class ModThumb : Border
{
    public static readonly StyledProperty<string?> PathProperty = AvaloniaProperty.Register<ModThumb, string?>(nameof(Path));
    public static readonly StyledProperty<string?> LetterProperty = AvaloniaProperty.Register<ModThumb, string?>(nameof(Letter));
    private const int MaxPixels = 160;
    private readonly Image image = new() { Stretch = Stretch.UniformToFill };
    private readonly TextBlock letter = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public ModThumb()
    {
        ClipToBounds = true;
        Child = new Panel { Children = { letter, image } };
    }

    public string? Path { get => GetValue(PathProperty); set => SetValue(PathProperty, value); }
    public string? Letter { get => GetValue(LetterProperty); set => SetValue(LetterProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LetterProperty) letter.Text = Letter;
        if (change.Property == PathProperty) _ = Load(Path);
        if (change.Property == BoundsProperty) letter.FontSize = Math.Max(10, Bounds.Height * .5);
    }

    private async Task Load(string? path)
    {
        image.Source = null;
        if (path is null) return;
        var bitmap = await Task.Run(() => Decode(path));
        // Rows are reused while scrolling, so the picture may belong to another mod by now.
        Dispatcher.UIThread.Post(() => { if (path == Path) image.Source = bitmap; });
    }

    private static Bitmap? Decode(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            return Bitmap.DecodeToWidth(file, MaxPixels);
        }
        catch (Exception) { return null; }   // a broken picture is never worth an error
    }
}
