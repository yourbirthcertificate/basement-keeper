using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

/// <param name="set">Changes the setting, or says why it can't.</param>
public sealed partial class OptionRow(RepentogonOption option, Action<OptionRow, bool> set) : ObservableObject
{
    public RepentogonOption Option => option;
    public string Title => option.Title;
    public string Text => option.Text;
    public string? Warning => option.Warning;
    [ObservableProperty] public partial bool IsOn { get; internal set; }
    /// <summary>Waiting for an answer to the warning.</summary>
    [ObservableProperty] public partial bool IsAsking { get; private set; }

    [RelayCommand]
    private void Flip()
    {
        if (!IsOn && Warning is not null) { IsAsking = !IsAsking; return; }
        set(this, !IsOn);
    }
    [RelayCommand]
    private void Confirm() { IsAsking = false; set(this, true); }
    [RelayCommand]
    private void Cancel() => IsAsking = false;
}

public sealed partial class RepentogonViewModel : ObservableObject
{
    private readonly MainViewModel main;
    private readonly Repentogon files;

    public RepentogonViewModel(MainViewModel main)
    {
        this.main = main;
        files = new Repentogon(main.Services.DataDir, main.Services.Process, main.Services.Launcher);
        LauncherOptions = Rows(OptionOwner.Launcher);
        GameOptions = Rows(OptionOwner.Game);
        IReadOnlyList<OptionRow> Rows(OptionOwner owner) => [.. Repentogon.Options.Where(o => o.Owner == owner).Select(o => new OptionRow(o, Set))];
    }

    public IReadOnlyList<OptionRow> LauncherOptions { get; }
    public IReadOnlyList<OptionRow> GameOptions { get; }
    public bool HasLauncherOptions { get; private set; }
    public bool HasGameOptions { get; private set; }
    internal RepentogonInstall? Install { get; private set; }
    public string Status => Install switch
    {
        null => "REPENTOGON isn't installed.",
        { Version: "" } => "REPENTOGON is installed.",
        var i => $"REPENTOGON {i.Version} is installed, since {Words.Day(i.Since)}.",
    };
    public string UpdateText => Install is null ? "Install REPENTOGON" : "Update or repair";

    internal void Update()
    {
        if (main.Paths is not { } paths) return;
        Install = Repentogon.Installed(paths, main.Settings.LauncherPath);
        HasLauncherOptions = Repentogon.HasFile(paths, OptionOwner.Launcher);
        HasGameOptions = Repentogon.HasFile(paths, OptionOwner.Game);
        foreach (var row in LauncherOptions.Concat(GameOptions)) row.IsOn = files.Get(paths, row.Option) ?? row.Option.Default;
        OnPropertyChanged("");
    }

    private void Set(OptionRow row, bool on)
    {
        if (main.Paths is not { } paths) return;
        Action? undo = null;
        var done = main.Try(() => undo = files.Set(paths, row.Option, on));
        main.Try(Update);
        if (done) main.Notice = new Notice($"{row.Title}: {(on ? "on" : "off")}", () => { main.Try(undo!); main.Try(Update); });
    }

    [RelayCommand]
    private Task OpenLauncher() => Start((_, launcher) => new LaunchPlan(launcher, [], null), "Opening the launcher.");

    [RelayCommand]
    private Task UpdateRepentogon() => Start(GameLauncher.Update, "The launcher is installing REPENTOGON. Follow its window.");

    private async Task Start(Func<GamePaths, string, LaunchPlan> plan, string done)
    {
        if (main.Paths is not { } paths || main.LauncherIsOpen() || await main.LauncherOrAsk() is not { } launcher) return;
        if (main.Try(() => main.Services.Start(plan(paths, launcher)))) main.Notice = new Notice(done);
    }
}
