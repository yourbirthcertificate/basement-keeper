using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;

namespace BasementKeeper.App.Tests;

public static class Shot
{
    /// <summary>Saves what the window shows now to artifacts/shots/{name}.png and returns the frame.</summary>
    public static WriteableBitmap Save(TopLevel window, string name)
    {
        var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("No frame was rendered. Show the window first.");
        var folder = Path.Combine(RepoRoot(), "artifacts", "shots");
        Directory.CreateDirectory(folder);
        frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        return frame;
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "BasementKeeper.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("Repo root not found.");
    }
}
