using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>A scribble on the paper or the wall. Decoration only: it takes no clicks and screen readers skip it.</summary>
public class Doodle : Control
{
    // Each drawing fills a box of 100 by 100. "o x y rx ry" is an oval, other strokes are points that a curve runs through,
    // and a stroke that starts with "l" keeps its corners.
    private static readonly Dictionary<string, string> Drawings = new()
    {
        ["kid"] = "o 48 30 25 23; o 39 29 2.5 4; o 57 28 2.5 4; 42 43 48 39 55 42; l 38 36 37 41; l 58 35 59 41; l 60 46 61 50; 40 53 37 66 36 78; 57 52 60 66 62 77; 36 78 48 81 62 77; 39 58 28 64 20 60; 59 58 70 62 80 52; l 43 80 42 95 36 96; l 55 80 56 94 63 95",
        ["poop"] = "50 8 58 18 54 26 42 30 34 38 42 46 62 44 68 36 60 28; 38 46 24 50 22 60 34 66 60 65 76 60 74 49 65 44; 26 63 11 69 10 82 26 90 56 91 84 88 91 76 86 66 75 61; o 40 74 3 5; o 60 73 3 5; 42 84 50 87 59 83",
        ["fly"] = "o 50 56 13 16; o 43 38 7 7; o 57 37 7 7; 40 50 18 30 6 42 16 56 38 58; 61 50 80 26 95 38 86 54 62 58; l 42 70 34 82; l 50 72 50 86; l 58 70 67 81; 20 12 28 6 34 14 27 20; 70 14 78 8 84 15",
        ["bomb"] = "o 44 62 29 28; l 55 36 60 28 71 33 66 42; 65 30 72 16 84 19; l 88 8 86 14; l 97 16 90 18; l 95 29 89 24; 28 56 32 47 40 43",
        ["key"] = "o 27 30 19 18; o 26 29 8 7; l 41 42 84 82; l 84 82 77 91; l 73 72 65 81; l 62 62 57 68",
        ["skull"] = "24 62 12 46 18 20 48 9 80 18 88 44 76 62; 24 62 25 74 30 78; 76 62 75 74 70 78; 30 78 31 91 50 93 69 91 70 78; o 35 45 10 11; o 64 44 10 11; l 50 56 45 66 55 66 50 56; l 42 79 42 91; l 50 80 50 92; l 58 79 58 91",
        ["spider"] = "l 50 0 50 34; o 50 46 9 9; o 50 66 15 17; 42 46 28 34 20 48; 41 50 24 46 12 62; 37 62 22 64 14 82; 39 72 30 80 28 95; 58 46 72 34 80 48; 59 50 76 46 88 62; 63 62 78 64 86 82; 61 72 70 80 72 95; o 46 45 1.5 2; o 54 45 1.5 2",
        ["heart"] = "50 30 40 13 20 12 9 28 14 50 32 70 50 88; 50 30 60 12 80 12 91 28 86 50 68 70 50 88; l 50 30 43 42 56 52 45 64 51 74",
        ["candle"] = "l 36 46 37 90; l 63 45 62 90; 36 46 50 41 63 45 50 50 36 46; 20 90 50 97 80 89; 20 90 50 84 80 89; l 50 44 50 36; 50 36 40 26 51 6 60 26 50 36; 37 56 42 64 37 68; l 24 18 30 22; l 76 18 70 22",
        ["cat"] = "l 24 40 21 10 42 24; l 60 24 80 9 78 40; 42 24 51 22 60 24; 24 40 20 60 34 76 52 79 70 75 82 58 78 40; l 32 42 40 50; l 40 42 32 50; l 61 42 69 50; l 69 42 61 50; l 48 58 55 58 51 62 48 58; 51 62 47 69 41 67; 51 62 56 69 62 66; l 5 52 20 55; l 6 66 21 62; l 82 54 97 50; l 81 61 96 64",
        ["web"] = "l 2 2 92 30; l 2 2 66 66; l 2 2 30 94; 34 12 30 24 26 26 17 30 11 33; 58 20 50 42 46 46 30 55 20 60; 82 27 74 56 66 66 44 80 28 88",
        ["tears"] = "20 10 8 32 18 42 30 33 20 10; 56 28 44 52 56 64 69 52 56 28; 30 62 20 82 30 92 41 82 30 62; 84 6 77 20 84 27 91 19 84 6",
        ["tally"] = "l 12 18 15 82; l 31 15 30 84; l 48 17 51 81; l 67 14 66 83; l 3 66 80 28; l 92 17 94 80",
    };

    public static readonly StyledProperty<string?> KindProperty = AvaloniaProperty.Register<Doodle, string?>(nameof(Kind));
    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<Doodle, IBrush?>(nameof(Ink));

    private readonly CachedDrawing _drawing;

    static Doodle()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<Doodle>(false);
        FocusableProperty.OverrideDefaultValue<Doodle>(false);
    }

    public Doodle()
    {
        _drawing = new CachedDrawing((context, size) => Draw(context, new Rect(size), Kind, Ink));
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
    }

    public static IReadOnlyCollection<string> Kinds => Drawings.Keys;

    public string? Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public IBrush? Ink { get => GetValue(InkProperty); set => SetValue(InkProperty, value); }

    public override void Render(DrawingContext context) =>
        _drawing.Render(context, Bounds.Size, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != KindProperty && change.Property != InkProperty) return;
        _drawing.Dispose();
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _drawing.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    private static void Draw(DrawingContext context, Rect box, string? kind, IBrush? ink)
    {
        if (kind is null || ink is null || !Drawings.TryGetValue(kind, out var strokes)) return;
        var scale = Math.Min(box.Width, box.Height) / 100;
        // One shape, so that crossing strokes don't show as darker dots in see-through ink.
        var shape = new StreamGeometry();
        using (var to = shape.Open())
            foreach (var (stroke, n) in strokes.Split(';', StringSplitOptions.TrimEntries).Select((s, n) => (s, n)))
            {
                var points = Wobble(Points(stroke), n).Select(p => p * scale).ToArray();
                to.BeginFigure(points[0], false);
                foreach (var p in points.Skip(1)) to.LineTo(p);
                to.EndFigure(false);
            }
        context.DrawGeometry(null, new Pen(ink, Math.Max(2, 3.6 * scale), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), shape);
    }

    private static List<Point> Points(string stroke)
    {
        var straight = stroke.StartsWith('l');
        var oval = stroke.StartsWith('o');
        var n = stroke.TrimStart('l', 'o', ' ').Split(' ').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        // A hand-drawn oval goes a little past its start.
        if (oval)
            return [.. Enumerable.Range(0, 39).Select(i => (Angle: -1.9 + i * Math.PI / 18, Grow: 1 + i * 0.002)).Select(a => new Point(n[0] + n[2] * a.Grow * Math.Cos(a.Angle), n[1] + n[3] * a.Grow * Math.Sin(a.Angle)))];
        var through = n.Chunk(2).Select(c => new Point(c[0], c[1])).ToArray();
        var line = new List<Point>();
        for (var i = 0; i < through.Length - 1; i++)
        {
            var (a, b, c, d) = (through[Math.Max(0, i - 1)], through[i], through[i + 1], through[Math.Min(through.Length - 1, i + 2)]);
            for (var step = 0; step < 12; step++)
            {
                var t = step / 12.0;
                line.Add(straight ? b + (c - b) * t
                    : (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t * t * t) * 0.5);
            }
        }
        line.Add(through[^1]);
        return line;
    }

    private static IEnumerable<Point> Wobble(List<Point> points, int stroke) =>
        points.Select(p => new Point(p.X + (Noise.Smooth(p.X / 9, p.Y / 9, stroke + 3) - 0.5) * 2.4, p.Y + (Noise.Smooth(p.X / 9, p.Y / 9, stroke + 60) - 0.5) * 2.4));
}
