using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BasementKeeper.App.Steam;
using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;
using Microsoft.Win32;

namespace BasementKeeper.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            var workshop = new SteamWorkshop(Environment.ProcessPath!);
            window.DataContext = new MainViewModel(RealServices(new WindowDialogs(window), workshop));
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => workshop.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static AppServices RealServices(IDialogs dialogs, IWorkshop workshop)
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var steam = OperatingSystem.IsWindows() &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string path ? Path.GetFullPath(path) : null;
        var process = new RunningProcess("isaac-ng");
        return new AppServices(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BasementKeeper"),
            chosen => chosen is null ? GameLocator.Find(steam, documents) : GameLocator.FromGameDir(chosen, steam, documents),
            process, new RunningProcess("REPENTOGONLauncher"), TimeProvider.System, plan => GameLauncher.Start(plan, process), dialogs, workshop,
            async (work, then) => { await Task.Run(work); then(); },
            CloseLauncher, new LauncherDownload(new HttpClient { Timeout = TimeSpan.FromMinutes(10) }), new Updates());
    }

    private static void CloseLauncher()
    {
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("REPENTOGONLauncher")) using (process) process.CloseMainWindow();
    }
}
