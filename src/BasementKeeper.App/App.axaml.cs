using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            window.DataContext = new MainViewModel(RealServices(new WindowDialogs(window)));
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static AppServices RealServices(IDialogs dialogs)
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var steam = OperatingSystem.IsWindows() &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string path ? Path.GetFullPath(path) : null;
        var process = new IsaacProcess();
        return new AppServices(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BasementKeeper"),
            chosen => chosen is null ? GameLocator.Find(steam, documents) : GameLocator.FromGameDir(chosen, steam, documents),
            process, TimeProvider.System, plan => GameLauncher.Start(plan, process), dialogs,
            new HttpClient { Timeout = TimeSpan.FromSeconds(20) },
            async (work, then) => { await Task.Run(work); then(); }, TimeSpan.FromSeconds(3.5));
    }
}
