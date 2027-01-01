using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace BasementKeeper.App.Controls;

/// <summary>Keeps a static drawing as a bitmap and draws it again only when its size or the screen scale changes.</summary>
internal sealed class CachedDrawing(Action<DrawingContext, Size> draw) : IDisposable
{
    private RenderTargetBitmap? _bitmap;
    private Size _size;
    private double _scale;

    public void Render(DrawingContext context, Size size, double scale)
    {
        if (size.Width < 1 || size.Height < 1)
            return;
        if (_bitmap is null || size != _size || scale != _scale)
        {
            Dispose();
            var pixels = PixelSize.FromSize(size, scale);
            // Plain pixels with our own scaling. A bitmap with a DPI of its own is drawn cropped above 100%.
            _bitmap = new RenderTargetBitmap(pixels);
            using var target = _bitmap.CreateDrawingContext();
            using (target.PushTransform(Matrix.CreateScale(scale, scale))) draw(target, size);
            (_size, _scale) = (size, scale);
        }
        context.DrawImage(_bitmap, new Rect(_bitmap.Size), new Rect(_bitmap.Size / scale));
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
    }
}
