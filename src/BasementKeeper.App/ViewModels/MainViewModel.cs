using System.ComponentModel;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const string LauncherName = "REPENTOGONLauncher.exe";
    private readonly SettingsStore settingsStore;

    public MainViewModel(AppServices services)
    {
        Services = services;
        settingsStore = new SettingsStore(services.DataDir);
        Settings = settingsStore.Load();
        LaunchMode = Settings.Mode;
        var guard = new WriteGuard(services.Process);
        Toggler = new ModToggler(guard);
        Saves = new SaveBackups(services.DataDir, guard, services.Clock);
        Ignored = new IgnoredFindings(services.DataDir);
        ModsPage = new ModsViewModel(this);
        DiagnosePage = new DiagnoseViewModel(this);
        BackupsPage = new BackupsViewModel(this);
        Paths = (Settings.GameDir is { } dir ? services.Locate(dir) : null) ?? services.Locate(null);
        IsGameRunning = services.Process.IsRunning();
        Refresh();
    }

    internal AppServices Services { get; }
    internal ModToggler Toggler { get; }
    internal SaveBackups Saves { get; }
    internal IgnoredFindings Ignored { get; }
    internal Settings Settings { get; private set; }
    internal GamePaths? Paths { get; private set; }
    internal IReadOnlyList<Mod> Mods { get; private set; } = [];
    internal LogReport? Report { get; private set; }
    /// <summary>Failures of mods that are still on and not ignored.</summary>
    internal IReadOnlyList<Finding> Problems { get; private set; } = [];

    public ModsViewModel ModsPage { get; }
    public DiagnoseViewModel DiagnosePage { get; }
    public BackupsViewModel BackupsPage { get; }
    public bool NeedsGame => Paths is null;
    public IReadOnlyList<LaunchMode> LaunchModes { get; } = [LaunchMode.Repentogon, LaunchMode.Vanilla];

    [ObservableProperty] public partial string CurrentPage { get; set; } = "mods";
    [ObservableProperty] public partial Notice? Notice { get; set; }
    [ObservableProperty] public partial int ProblemCount { get; private set; }
    [ObservableProperty] public partial bool IsGameRunning { get; private set; }
    [ObservableProperty] public partial LaunchMode LaunchMode { get; set; }

    partial void OnLaunchModeChanged(LaunchMode value)
    {
        if (value == Settings.Mode) return;
        Remember(s => s with { Mode = value });
        ModsPage.ProfileMayHaveChanged();
    }

    public void Refresh() => Try(() =>
    {
        Mods = Paths is null ? [] : ModScanner.Scan(Paths.ModsDir);
        Report = Paths is null ? null : LogReader.Read(Path.Combine(Paths.DocsDir, "log.txt"), Mods);
        Problems = [.. Report?.Findings.Where(f => f.Mod is not { Enabled: false } && !Ignored.IsIgnored(Report.Started, f)) ?? []];
        ProblemCount = Problems.Count;
        ModsPage.Update();
        DiagnosePage.Update();
        BackupsPage.Update();
    });

    /// <summary>Called on a timer, so the log is read again as soon as Isaac closes.</summary>
    public void CheckGame()
    {
        var running = Services.Process.IsRunning();
        if (IsGameRunning && !running) Refresh();
        IsGameRunning = running;
    }

    [RelayCommand]
    private void Go(string page) => CurrentPage = page;

    [RelayCommand]
    private void Undo()
    {
        var undo = Notice?.Undo;
        Notice = null;
        undo?.Invoke();
    }

    [RelayCommand]
    private async Task ChooseGame()
    {
        if (await Services.Dialogs.PickFolder("Choose the folder that has isaac-ng.exe in it") is not { } dir) return;
        if (Services.Locate(dir) is not { } paths)
        {
            Notice = new Notice("That folder has no isaac-ng.exe in it. Choose The Binding of Isaac Rebirth folder.");
            return;
        }
        Paths = paths;
        Notice = null;
        Remember(s => s with { GameDir = dir });
        OnPropertyChanged(nameof(NeedsGame));
        Refresh();
    }

    [RelayCommand]
    private async Task Play()
    {
        if (Paths is null) return;
        if (Services.Process.IsRunning()) { Notice = new Notice("Isaac is already running."); return; }

        var plan = GameLauncher.Plan(Paths, LaunchMode, Settings.LauncherPath);
        if (plan.Problem is not null)
        {
            if (await Services.Dialogs.PickProgram(plan.Problem) is not { } launcher) return;
            if (!Path.GetFileName(launcher).Equals(LauncherName, StringComparison.OrdinalIgnoreCase))
            {
                Notice = new Notice($"That isn't {LauncherName}.");
                return;
            }
            Remember(s => s with { LauncherPath = launcher });
            plan = GameLauncher.Plan(Paths, LaunchMode, launcher);
        }

        var backupProblem = await BackUpBeforePlaying(Paths);
        if (Try(() => Services.Start(plan))) Notice = new Notice(backupProblem ?? "Starting Isaac.");
    }

    private async Task<string?> BackUpBeforePlaying(GamePaths paths)
    {
        if (BackupsPage.NeedsAccount) return "Starting Isaac. Your saves weren't backed up, because Backups doesn't know which Steam account is yours.";
        var account = BackupsPage.Account;
        try
        {
            await Task.Run(() => Saves.Create(paths, account, manual: false));
            BackupsPage.Update();
            return null;
        }
        catch (Exception e) when (IsExpected(e)) { return $"Starting Isaac. Your saves could not be backed up: {e.Message}"; }
    }

    internal void SetEnabled(Mod mod, bool on)
    {
        var done = Try(() => Toggler.Set(mod, on));
        if (!done && !Directory.Exists(mod.FullPath)) Notice = new Notice($"{mod.DisplayName} is no longer in the mods folder.");
        Refresh();
        if (done) Notice = new Notice($"{mod.DisplayName} is {(on ? "on" : "off")}", () => { Try(() => Toggler.Set(mod, !on)); Refresh(); });
    }

    internal void Remember(Func<Settings, Settings> change)
    {
        Settings = change(Settings);
        Try(() => settingsStore.Save(Settings));
    }

    /// <summary>Runs something that touches files. Shows the reason and returns false if it fails.</summary>
    internal bool Try(Action action)
    {
        try { action(); return true; }
        catch (Exception e) when (IsExpected(e)) { Notice = new Notice(e.Message); return false; }
    }

    private static bool IsExpected(Exception e) =>
        e is GameRunningException or IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception;
}
