using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed partial class SettingsViewModel(MainViewModel main) : ObservableObject
{
    public MainViewModel Main => main;
    public string? GameDir => main.Paths?.GameDir;
    public string? LauncherPath => main.Settings.LauncherPath;
    public string LauncherText => LauncherPath is not { } path ? "Not chosen yet." : File.Exists(path) ? path : $"{path} (it isn't there any more)";
    public string LauncherButton => LauncherPath is null ? "Choose" : "Change";
    public string DataDir => main.Services.DataDir;
    public string Version => $"Version {typeof(SettingsViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]}";

    public bool BackUpOnPlay => main.Settings.BackUpOnPlay;
    public IReadOnlyList<int> KeepChoices { get; } = [10, 20, 50, 100];
    public int BackupsToKeep
    {
        get => main.Settings.BackupsToKeep;
        set
        {
            if (!KeepChoices.Contains(value) || value == BackupsToKeep) return;
            main.Remember(s => s with { BackupsToKeep = value });
            main.Saves.AutomaticToKeep = value;
            OnPropertyChanged();
        }
    }

    internal void Update() => OnPropertyChanged("");

    [RelayCommand]
    private void FlipBackUp()
    {
        main.Remember(s => s with { BackUpOnPlay = !s.BackUpOnPlay });
        OnPropertyChanged(nameof(BackUpOnPlay));
    }

    [RelayCommand]
    private void OpenGame() => Open(GameDir);
    [RelayCommand]
    private void OpenMods() => Open(main.Paths?.ModsDir);
    [RelayCommand]
    private void OpenLog() => Open(main.Paths?.DocsDir);
    [RelayCommand]
    private void OpenData() { if (main.Try(() => Directory.CreateDirectory(DataDir))) Open(DataDir); }
    private void Open(string? dir) { if (dir is not null) main.Try(() => main.Services.Dialogs.Open(dir)); }

    [RelayCommand]
    private void ForgetIgnored()
    {
        if (!main.Try(main.Ignored.Forget)) return;
        main.Refresh();
        main.Notice = new Notice("Ignored problems show up again.");
    }
}
