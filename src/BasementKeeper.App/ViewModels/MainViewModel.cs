using System.ComponentModel;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const string LauncherName = "REPENTOGONLauncher.exe";
    private readonly SettingsStore settingsStore;
    private readonly bool settingsReadable;

    public MainViewModel(AppServices services)
    {
        Services = services;
        settingsStore = new SettingsStore(services.DataDir);
        Settings = new Settings();
        settingsReadable = Try(() => Settings = settingsStore.Load());
        LaunchMode = Settings.Mode;
        var guard = new WriteGuard(services.Process);
        Toggler = new ModToggler(guard);
        Saves = new SaveBackups(services.DataDir, guard, services.Clock) { AutomaticToKeep = Settings.BackupsToKeep };
        Reinstaller = new ModReinstaller(services.DataDir, guard);
        Runs = new SavedRuns(services.DataDir);
        Launch = new LaunchViewModel(this);
        Updates = new UpdatesViewModel(this);
        Ignored = new IgnoredFindings(services.DataDir);
        Order = new LoadOrder(services.DataDir, guard, CommunityRules.BuiltIn);
        ModsPage = new ModsViewModel(this);
        DiagnosePage = new DiagnoseViewModel(this);
        BackupsPage = new BackupsViewModel(this);
        WorkshopPage = new WorkshopViewModel(this);
        RepentogonPage = new RepentogonViewModel(this);
        SettingsPage = new SettingsViewModel(this);
        Try(() => Paths = (Settings.GameDir is { } dir ? services.Locate(dir) : null) ?? services.Locate(null));
        IsGameRunning = services.Process.IsRunning();
        Refresh();
        if (!settingsReadable) Notice = new Notice("Your settings can't be read right now. Changes to them won't be kept until you restart the app.");
    }

    internal AppServices Services { get; }
    internal ModToggler Toggler { get; }
    internal SaveBackups Saves { get; }
    internal ModReinstaller Reinstaller { get; }
    internal SavedRuns Runs { get; }
    internal RunChanges? RunChanges { get; private set; }
    public LaunchViewModel Launch { get; }
    public UpdatesViewModel Updates { get; }
    internal IgnoredFindings Ignored { get; }
    internal LoadOrder Order { get; }
    internal Settings Settings { get; private set; }
    internal GamePaths? Paths { get; private set; }
    internal IReadOnlyList<Mod> Mods { get; private set; } = [];
    internal LogReport? Report { get; private set; }
    internal bool LogIsLocked { get; private set; }
    /// <summary>Failures of mods that are still on and not ignored.</summary>
    internal IReadOnlyList<Finding> Problems { get; private set; } = [];

    public ModsViewModel ModsPage { get; }
    public DiagnoseViewModel DiagnosePage { get; }
    public BackupsViewModel BackupsPage { get; }
    public WorkshopViewModel WorkshopPage { get; }
    public RepentogonViewModel RepentogonPage { get; }
    public SettingsViewModel SettingsPage { get; }
    public bool NeedsGame => Paths is null;
    public IReadOnlyList<LaunchMode> LaunchModes { get; } = [LaunchMode.Repentogon, LaunchMode.Vanilla];

    [ObservableProperty] public partial string CurrentPage { get; set; } = "mods";
    [ObservableProperty] public partial Notice? Notice { get; set; }
    [ObservableProperty] public partial RunWarning? RunWarning { get; private set; }
    [ObservableProperty] public partial int ProblemCount { get; private set; }
    [ObservableProperty] public partial bool IsGameRunning { get; private set; }
    [ObservableProperty] public partial LaunchMode LaunchMode { get; set; }

    partial void OnCurrentPageChanged(string value) { if (value == "workshop") WorkshopPage.Opened(); }

    partial void OnLaunchModeChanged(LaunchMode value)
    {
        if (value == Settings.Mode) return;
        Remember(s => s with { Mode = value });
        ModsPage.Update();
    }

    public void Refresh() => Try(() =>
    {
        Mods = Paths is null ? [] : Order.WithOwnNames(ModScanner.Scan(Paths.ModsDir));
        ReadLog();
        Problems = [.. Report?.Findings.Where(f => f.Mod is not { Enabled: false } && !Ignored.IsIgnored(Report.Started, f)) ?? []];
        ProblemCount = Problems.Count;
        RepentogonPage.Update();
        ModsPage.Update();
        DiagnosePage.Update();
        BackupsPage.Update();
        SettingsPage.Update();
        // While Isaac runs, the run on disk may be half written.
        if (!Services.Process.IsRunning()) RunChanges = Paths is null ? null : Runs.Check(Paths, BackupsPage.Account, Mods);
    });

    private void ReadLog()
    {
        (Report, LogIsLocked) = (null, false);
        try { if (Paths is not null) Report = LogReader.Read(Path.Combine(Paths.DocsDir, "log.txt"), Mods); }
        catch (Exception e) when (IsExpected(e)) { LogIsLocked = true; }
    }

    /// <summary>Called on a timer, so the log is read again as soon as Isaac closes.</summary>
    public void CheckGame()
    {
        var running = Services.Process.IsRunning();
        var closed = IsGameRunning && !running;
        IsGameRunning = running;
        if (closed) Refresh();
        Launch.Check();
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
        if (await Ask(d => d.PickFolder("Choose the folder that has isaac-ng.exe in it")) is not { } dir) return;
        if (Services.Locate(dir) is not { } paths)
        {
            Notice = new Notice("That folder has no isaac-ng.exe in it. Choose The Binding of Isaac Rebirth folder.");
            return;
        }
        Paths = paths;
        Notice = new Notice($"Using {paths.GameDir}");
        Remember(s => s with { GameDir = paths.GameDir });
        OnPropertyChanged(nameof(NeedsGame));
        OnPropertyChanged(nameof(CanPressPlay));
        Refresh();
    }

    public bool CanPressPlay => !NeedsGame && !Launch.IsBusy;
    internal void BusyChanged() => OnPropertyChanged(nameof(CanPressPlay));

    [RelayCommand]
    private async Task Play()
    {
        if (!CanPlay()) return;
        Refresh();   // mods may have been changed outside the app
        if (RunChanges is { } changes) { RunWarning = Warn(changes); return; }
        await Start(Settings.BackUpOnPlay ? await BackUpBeforePlaying(Paths!) : null);
    }

    /// <summary>The run may be lost, so this only goes on with a copy of it.</summary>
    [RelayCommand]
    private async Task PlayAnyway()
    {
        RunWarning = null;
        if (!CanPlay()) return;
        if (await BackUpBeforePlaying(Paths!) is { } problem)
        {
            Notice = new Notice(problem.Replace("Starting Isaac. ", "Isaac wasn't started, to keep your run safe. ", StringComparison.Ordinal));
            return;
        }
        await Start(null);
    }

    [RelayCommand]
    private void CancelPlay() => RunWarning = null;

    /// <summary>Switches the mods back to how they were when the run was saved.</summary>
    [RelayCommand]
    private void PutModsBack()
    {
        RunWarning = null;
        if (RunChanges is not { } changes || ModsAreBusy()) return;
        var back = Mods.Where(m => changes.NowOff.Concat(changes.NowOn).Contains(m.Folder, StringComparer.OrdinalIgnoreCase)).ToDictionary(m => m, m => changes.NowOff.Contains(m.Folder, StringComparer.OrdinalIgnoreCase));
        var done = Try(() => Toggler.SetMany(back));
        Refresh();
        if (done) Notice = new Notice(RunChanges is null ? "Your mods fit your saved run again." : "Some mods are gone or in another order, so your saved run may still not load.",
            () => { Try(() => Toggler.SetMany(back.ToDictionary(b => b.Key, b => !b.Value))); Refresh(); });
    }

    private RunWarning Warn(RunChanges changes)
    {
        List<string> lines = [];
        if (changes.NowOff.Count > 0) lines.Add($"Now off: {Names(changes.NowOff)}.");
        if (changes.NowOn.Count > 0) lines.Add($"Now on: {Names(changes.NowOn)}.");
        if (changes.Reordered) lines.Add("The load order is different.");
        var slots = string.Join(" and ", changes.Slots);
        return new RunWarning("Your unfinished run may be lost", $"The run in save slot {slots} was made with other mods. Isaac deletes a run that it can't load.\n\n{string.Join("\n", lines)}", changes.NowOff.Count + changes.NowOn.Count > 0);

        string Names(IReadOnlyList<string> folders) => string.Join(", ", folders.Take(5).Select(f => Mods.FirstOrDefault(m => m.Folder.Equals(f, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? f))
            + (folders.Count > 5 ? $" and {folders.Count - 5} more" : "");
    }

    private bool CanPlay()
    {
        if (Paths is null) return false;
        if (Services.Process.IsRunning()) { Notice = new Notice("Isaac is already running."); return false; }
        return LaunchMode == LaunchMode.Vanilla || (!LauncherIsOpen() && HasLauncher());
    }

    private async Task Start(string? backupProblem)
    {
        var plan = GameLauncher.Plan(Paths!, LaunchMode, Settings.LauncherPath);
        await Task.Run(Services.Workshop.Close);   // or Steam thinks Isaac is already running
        if (!Try(() => Services.Start(plan))) return;
        if (LaunchMode == LaunchMode.Repentogon) Launch.Begin(update: false);
        Notice = new Notice(backupProblem ?? "Starting Isaac.");
    }

    /// <summary>Only one launcher can be open. Says so if it is.</summary>
    internal bool LauncherIsOpen()
    {
        if (!Services.Launcher.IsRunning()) return false;
        Notice = new Notice("The REPENTOGON launcher is already open. Use its window, or close it first.");
        return true;
    }

    /// <summary>Shows where to get the launcher if it isn't there.</summary>
    internal bool HasLauncher()
    {
        if (File.Exists(Settings.LauncherPath)) return true;
        RepentogonPage.Update();
        CurrentPage = "repentogon";
        Notice = new Notice("REPENTOGON needs its official launcher first.");
        return false;
    }

    [RelayCommand]
    private async Task ChooseLauncher()
    {
        if (await Ask(d => d.PickProgram($"Choose where {LauncherName} is.")) is not { } launcher) return;
        if (!Path.GetFileName(launcher).Equals(LauncherName, StringComparison.OrdinalIgnoreCase)) { Notice = new Notice($"That isn't {LauncherName}."); return; }
        Remember(s => s with { LauncherPath = launcher });
        Refresh();
    }

    private async Task<string?> BackUpBeforePlaying(GamePaths paths)
    {
        if (BackupsPage.NeedsAccount) return "Starting Isaac. Your saves weren't backed up, because Backups doesn't know which Steam account is yours.";
        var account = BackupsPage.Account;
        try
        {
            var made = await Task.Run(() => Saves.Create(paths, account, manual: false));
            BackupsPage.Update();
            return made is { HasMainSaves: true } ? null : "Starting Isaac. Your main saves were not found, so they weren't backed up.";
        }
        catch (Exception e) when (IsExpected(e)) { return $"Starting Isaac. Your saves could not be backed up: {e.Message}"; }
    }

    /// <summary>The crash finder decides which mods are on until it is done.</summary>
    internal bool ModsAreBusy()
    {
        if (DiagnosePage.Crash.IsIdle) return false;
        Notice = new Notice(CrashFinderViewModel.Busy);
        return true;
    }

    internal void SetEnabled(Mod mod, bool on)
    {
        if (ModsAreBusy()) { Refresh(); return; }
        var done = Try(() => Toggler.Set(mod, on));
        if (!done && !Directory.Exists(mod.FullPath)) Notice = new Notice($"{mod.DisplayName} is no longer in the mods folder.");
        Refresh();
        var neededBy = on ? [] : ModsPage.NeededBy(mod).Where(m => m.Enabled).Select(m => m.DisplayName).ToList();
        var text = $"{mod.DisplayName} is {(on ? "on" : "off")}" + (neededBy.Count switch { 0 => "", 1 => $". {neededBy[0]} needs it.", var n => $". {n} mods need it." });
        if (done && RunChanges is { } changes) text += $". Your unfinished run in slot {string.Join(" and ", changes.Slots)} may not load like this.";
        if (done) Notice = new Notice(text, () => { Try(() => Toggler.Set(mod, !on)); Refresh(); });
    }

    internal void Remember(Func<Settings, Settings> change)
    {
        Settings = change(Settings);
        if (settingsReadable) Try(() => settingsStore.Save(Settings));
    }

    private async Task<string?> Ask(Func<IDialogs, Task<string?>> question)
    {
        try { return await question(Services.Dialogs); }
        catch (Exception e) { Notice = new Notice($"Windows couldn't open the file window: {e.Message}"); return null; }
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
