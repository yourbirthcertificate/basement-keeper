using Avalonia;
using Avalonia.Headless;
using BasementKeeper.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace BasementKeeper.App.Tests;

/// <summary>Runs the real App, theme and fonts included, without a desktop. Use [AvaloniaFact] on tests.</summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<global::BasementKeeper.App.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
