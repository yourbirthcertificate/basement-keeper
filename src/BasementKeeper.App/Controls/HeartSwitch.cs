using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>An on/off switch drawn as a heart: full and red when on, dark and empty when off.</summary>
public class HeartSwitch : ToggleButton
{
    private static readonly Size HitArea = new(42, 40);
    private static readonly Size Drawing = new(30, 28);
    private static readonly Color Ink = Color.Parse("#25160f");

    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<HeartSwitch, string?>(nameof(Label));

    private readonly Geometry _heart = Geometry.Parse(
        "M15.2 26.2C8.6 20.8 1.6 15.6 2.1 8.8 2.7 1.8 11.9 0.9 15.1 7.3 17.4 0.7 27.4 1.2 28 8.4 28.4 15 21.4 20.6 15.2 26.2Z");
    private readonly Geometry _shine = Geometry.Parse("M7 11.2C6.8 8.8 8 7.1 10.4 6.9");
    private readonly Geometry _hollow = Geometry.Parse(
        "M15.1 21.6C10.4 17.7 5.9 14 6.2 9.3 6.6 5.2 12.2 5.1 15.2 10.8 17.8 5 23.4 5.3 23.9 9 24 13.4 19.6 17.5 15.1 21.6Z");

    static HeartSwitch() =>
        AffectsRender<HeartSwitch>(IsCheckedProperty, IsPressedProperty, IsPointerOverProperty);

    /// <summary>What the switch controls, read out by screen readers.</summary>
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    // Its own style key, so no button theme draws behind the heart.
    protected override Type StyleKeyOverride => typeof(HeartSwitch);

    public override void Render(DrawingContext context)
    {
        // An invisible fill makes the whole area clickable, not just the heart.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var on = IsChecked == true;
        var fill = (on, IsPointerOver) switch
        {
            (true, false) => Color.Parse("#c42222"),
            (true, true) => Color.Parse("#d83030"),
            (false, false) => Color.Parse("#3a241a"),
            (false, true) => Color.Parse("#553626"),
        };
        var scale = IsPressed ? 0.82 : 0.97;
        var centred = Matrix.CreateTranslation(-Drawing.Width / 2, -Drawing.Height / 2)
            * Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2);
        using (context.PushTransform(centred))
        {
            context.DrawGeometry(new SolidColorBrush(fill), Line(Ink, 2.6), _heart);
            if (on)
                context.DrawGeometry(null, Line(Color.Parse("#ffc9b5"), 2.3), _shine);
            else
                context.DrawGeometry(null, Line(Color.Parse("#6f5140"), 1.4), _hollow);
        }
    }

    /// <summary>With a Command, the command decides. The heart then only follows IsChecked, so a refused change never shows.</summary>
    protected override void Toggle()
    {
        if (Command is null) base.Toggle();
    }

    protected override Size MeasureOverride(Size availableSize) => HitArea;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty)
            AutomationProperties.SetName(this, Label);
    }

    private static Pen Line(Color color, double width) =>
        new(new SolidColorBrush(color), width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
}
