using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>A sheet of stained paper with a torn, inked edge. The child is laid out as in any Decorator.</summary>
public class PaperPanel : Decorator
{
    private const double Inset = 5;      // the edge wanders this far to either side
    private const double Step = 5;       // distance between outline points

    public static readonly StyledProperty<int> SeedProperty =
        AvaloniaProperty.Register<PaperPanel, int>(nameof(Seed));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<PaperPanel, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> EdgeProperty =
        AvaloniaProperty.Register<PaperPanel, IBrush?>(nameof(Edge));

    public static readonly StyledProperty<double> EdgeThicknessProperty =
        AvaloniaProperty.Register<PaperPanel, double>(nameof(EdgeThickness), 3);

    private readonly CachedDrawing _drawing;

    public PaperPanel() => _drawing = new CachedDrawing(Draw);

    public int Seed { get => GetValue(SeedProperty); set => SetValue(SeedProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Edge { get => GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }
    public double EdgeThickness { get => GetValue(EdgeThicknessProperty); set => SetValue(EdgeThicknessProperty, value); }

    public static IReadOnlyList<Point> Outline(Size size, int seed) =>
        [.. Walk(size).Select(p => Tear(p.Point, size, seed))];

    public override void Render(DrawingContext context) =>
        _drawing.Render(context, Bounds.Size, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SeedProperty || change.Property == FillProperty
            || change.Property == EdgeProperty || change.Property == EdgeThicknessProperty)
        {
            _drawing.Dispose();
            InvalidateVisual();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _drawing.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Points along the straight sheet edge, each with the direction that leads into the paper.</summary>
    private static IEnumerable<(Point Point, Vector Inward)> Walk(Size size)
    {
        var inset = Math.Min(Inset, Math.Min(size.Width, size.Height) / 4);
        var sheet = new Rect(size).Deflate(inset);
        Point[] corners = [sheet.TopLeft, sheet.TopRight, sheet.BottomRight, sheet.BottomLeft];
        for (var i = 0; i < 4; i++)
        {
            Vector side = corners[(i + 1) % 4] - corners[i];
            var steps = Math.Max(1, (int)Math.Ceiling(side.Length / Step));
            var along = side.Length > 0 ? side / side.Length : default;
            var inward = new Vector(-along.Y, along.X);
            for (var n = 0; n < steps; n++)
                yield return (corners[i] + side * n / steps, n == 0 ? inward + along : inward);
        }
    }

    private static Point Tear(Point p, Size size, int seed)
    {
        var reach = 2 * Math.Min(Inset, Math.Min(size.Width, size.Height) / 4);
        var dx = (Noise.Rough(p.X / 30, p.Y / 30, seed * 31) - 0.5) * reach;
        var dy = (Noise.Rough(p.X / 30, p.Y / 30, seed * 31 + 7) - 0.5) * reach;
        return new Point(p.X + dx, p.Y + dy);
    }

    private void Draw(DrawingContext context, Size size)
    {
        var outline = Outline(size, Seed);
        context.DrawGeometry(Edge, null, new PolylineGeometry(outline, true));

        // A second, slightly different outline inside the first leaves an ink line of uneven width.
        var inner = Walk(size).Select((p, i) =>
            outline[i] + p.Inward * EdgeThickness * (0.55 + 0.9 * Noise.Smooth(i / 5.0, 0, Seed + 90)));
        var sheet = new PolylineGeometry([.. inner], true);
        context.DrawGeometry(Fill, null, sheet);
        using (context.PushGeometryClip(sheet))
        {
            DrawStains(context, size);
            DrawFibres(context, size);
            // Several wide, faint strokes add up to a soft, darker rim.
            for (var width = 4; width <= 44; width += 5)
                context.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(7, 84, 45, 16)), width), sheet);
        }
    }

    /// <summary>Dried spills: an uneven shape, a little darker than the paper, with a thin rim where the liquid stopped.</summary>
    private void DrawStains(DrawingContext context, Size size)
    {
        var diagonal = Math.Sqrt(size.Width * size.Width + size.Height * size.Height);
        Stain(0.97, 0.06, 0.085, 11);
        Stain(0.86, 0.035, 0.014, 12);
        Stain(0.965, 0.25, 0.010, 13);
        Stain(0.03, 0.95, 0.10, 14);
        Stain(0.145, 0.955, 0.016, 15);
        Stain(0.185, 0.975, 0.007, 16);

        void Stain(double x, double y, double radius, int salt)
        {
            var center = new Point((x + (Noise.At(salt, 0, Seed) - 0.5) * 0.02) * size.Width, (y + (Noise.At(salt, 1, Seed) - 0.5) * 0.02) * size.Height);
            var shape = new PolylineGeometry([.. Enumerable.Range(0, 120).Select(i =>
            {
                var way = new Vector(Math.Cos(i * Math.PI / 60), Math.Sin(i * Math.PI / 60));
                var wobble = 0.7 + 0.45 * Noise.Smooth(way.X * 1.5 + 9, way.Y * 1.5 + 9, Seed * 17 + salt) + 0.15 * Noise.Smooth(way.X * 5 + 9, way.Y * 5 + 9, Seed * 17 + salt);
                return center + way * radius * diagonal * wobble;
            })], true);
            context.DrawGeometry(new SolidColorBrush(Color.FromArgb(18, 110, 60, 20)), new Pen(new SolidColorBrush(Color.FromArgb(38, 110, 60, 20)), 2.5), shape);
        }
    }

    private void DrawFibres(DrawingContext context, Size size)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(30, 84, 45, 16)), 1);
        var count = (int)(size.Width * size.Height / 9000);
        for (var i = 0; i < count; i++)
        {
            var start = new Point(Noise.At(i, 20, Seed) * size.Width, Noise.At(i, 21, Seed) * size.Height);
            var turn = Noise.At(i, 22, Seed) * Math.PI;
            var length = 2 + 7 * Noise.At(i, 23, Seed);
            context.DrawLine(pen, start, start + new Vector(Math.Cos(turn), Math.Sin(turn)) * length);
        }
    }
}
