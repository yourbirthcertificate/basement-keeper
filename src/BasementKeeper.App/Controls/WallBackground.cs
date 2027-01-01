using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>A basement brick wall that gets darker towards the edges of the window.</summary>
public class WallBackground : Control
{
    private const double BrickWidth = 62;
    private const double BrickHeight = 39;
    private static readonly Color Wall = Color.Parse("#4a352b");
    private static readonly Color Mortar = Color.Parse("#291a14");
    private static readonly Color Chip = Color.Parse("#5c4437");

    private readonly CachedDrawing _drawing = new(Draw);

    public override void Render(DrawingContext context) =>
        _drawing.Render(context, Bounds.Size, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _drawing.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    private static void Draw(DrawingContext context, Size size)
    {
        context.FillRectangle(new SolidColorBrush(Wall), new Rect(size));
        var mortar = new Pen(new SolidColorBrush(Mortar), 4, lineCap: PenLineCap.Round);
        var chip = new Pen(new SolidColorBrush(Chip), 2, lineCap: PenLineCap.Round);

        for (var row = 0; row * BrickHeight < size.Height + BrickHeight; row++)
        {
            for (var column = -1; column * BrickWidth < size.Width + BrickWidth; column++)
            {
                // A brick owns the seams at its top and left. Its neighbours own the others.
                Point topLeft = Corner(column, row), topRight = Corner(column + 1, row);
                Point bottom = Corner(column, row) + new Vector(Jitter(column, row, 5) * 4, BrickHeight);

                var shade = Noise.At(column, row, 1);
                if (shade < 0.45)
                {
                    var tint = shade < 0.22 ? Color.FromArgb(40, 20, 10, 6) : Color.FromArgb(22, 190, 130, 95);
                    context.FillRectangle(new SolidColorBrush(tint), new Rect(topLeft, new Size(BrickWidth, BrickHeight)));
                }
                context.DrawGeometry(null, mortar, Seam(topLeft, topRight, Jitter(column, row, 6) * 5));
                context.DrawGeometry(null, mortar, Seam(topLeft, bottom, Jitter(column, row, 7) * 5));
                if (Noise.At(column, row, 8) < 0.5)
                {
                    var start = topLeft + new Vector(9 + 12 * Noise.At(column, row, 9), 8);
                    context.DrawLine(chip, start, start + new Vector(9 + 17 * Noise.At(column, row, 10), Jitter(column, row, 11)));
                }
            }
        }

        context.FillRectangle(new RadialGradientBrush
        {
            Center = new RelativePoint(0.6, 0.4, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.6, 0.4, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.85, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.85, RelativeUnit.Relative),
            GradientStops = { new(Color.FromArgb(0, 15, 8, 5), 0.4), new(Color.FromArgb(190, 15, 8, 5), 1) },
        }, new Rect(size));
    }

    private static Point Corner(int column, int row)
    {
        var shift = row % 2 == 0 ? 0 : BrickWidth / 2;
        return new Point(column * BrickWidth + shift + Jitter(column, row, 3) * 5, row * BrickHeight + Jitter(column, row, 4) * 2.5);
    }

    private static double Jitter(int column, int row, int salt) => Noise.At(column, row, salt) * 2 - 1;

    private static StreamGeometry Seam(Point from, Point to, double bend)
    {
        var line = to - from;
        var middle = from + line / 2 + new Vector(-line.Y, line.X) / Math.Sqrt(line.X * line.X + line.Y * line.Y) * bend;
        var seam = new StreamGeometry();
        using var draw = seam.Open();
        draw.BeginFigure(from, false);
        draw.QuadraticBezierTo(middle, to);
        draw.EndFigure(false);
        return seam;
    }
}
