using Avalonia;

namespace BasementKeeper.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is [Steam.SteamWorker.Argument]) Steam.SteamWorker.Run().GetAwaiter().GetResult();
        else BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
