using Avalonia;
using Velopack;

namespace BasementKeeper.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Has to be first: the installer and updater start the app with their own arguments.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        if (args is [Steam.SteamWorker.Argument]) Steam.SteamWorker.Run().GetAwaiter().GetResult();
        else BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
