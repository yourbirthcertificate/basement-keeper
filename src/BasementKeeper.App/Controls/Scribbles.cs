using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>The faint doodles behind a page. Each page has its own, except REPENTOGON, where the text fills the sheet.</summary>
public class Scribbles : Panel
{
    private static readonly Dictionary<string, string[]> Pages = new()
    {
        ["mods"] = ["kid", "fly", "tears"],
        ["workshop"] = ["poop", "key", "fly"],
        ["diagnose"] = ["skull", "bomb", "tally"],
        ["backups"] = ["cat", "heart", "candle"],
        ["settings"] = ["spider", "key", "heart"],
    };

    public static readonly StyledProperty<string?> PageProperty = AvaloniaProperty.Register<Scribbles, string?>(nameof(Page));
    public static readonly StyledProperty<IBrush?> InkProperty = Doodle.InkProperty.AddOwner<Scribbles>();

    private readonly Doodle[] _doodles = [Spot(118, 46, 0, 6), Spot(66, 236, 14, -14), Spot(78, 96, 168, 11)];

    public Scribbles()
    {
        IsHitTestVisible = false;
        foreach (var doodle in _doodles) doodle[!Doodle.InkProperty] = this[!InkProperty];
        Children.AddRange(_doodles);
    }

    public string? Page { get => GetValue(PageProperty); set => SetValue(PageProperty, value); }
    public IBrush? Ink { get => GetValue(InkProperty); set => SetValue(InkProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PageProperty) return;
        var kinds = Pages.GetValueOrDefault(Page ?? "");
        for (var i = 0; i < _doodles.Length; i++) _doodles[i].Kind = kinds?[i];
    }

    private static Doodle Spot(double size, double right, double bottom, double turn) => new()
    {
        Width = size, Height = size, Margin = new Thickness(0, 0, right, bottom), RenderTransform = new RotateTransform(turn),
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
    };
}
