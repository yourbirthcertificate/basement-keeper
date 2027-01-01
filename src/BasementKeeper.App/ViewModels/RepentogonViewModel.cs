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

public sealed record MemoryChoice(string Value)
{
    public override string ToString() => Value switch { "1024M" => "1 GB (standard)", "2048M" => "2 GB", "512M" => "512 MB", _ => Value };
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
    public MemoryChoice? LuaMemory { get; private set; }
    public IReadOnlyList<MemoryChoice> LuaMemories { get; private set; } = [];

    [RelayCommand]
    private void PickLuaMemory(MemoryChoice choice)
    {
        if (main.Paths is not { } paths || choice == LuaMemory) return;
        Action? undo = null;
        var done = main.Try(() => undo = files.SetLuaMemory(paths, choice.Value));
        main.Try(Update);
        if (done) main.Notice = new Notice($"Memory for mods: {choice}", () => { main.Try(undo!); main.Try(Update); });
    }

    public bool HasLauncher { get; private set; }
    /// <summary>What the download would be, once asked for.</summary>
    [ObservableProperty] public partial LauncherRelease? Offer { get; private set; }
    public string? OfferText => Offer is { } o ? $"Version {o.Version}, {o.Size / 1_000_000.0:0} MB, from github.com/TeamREPENTOGON." : null;
    public string DownloadFolder => Path.Combine(main.Services.DataDir, "REPENTOGONLauncher");
    [ObservableProperty] public partial bool IsDownloading { get; private set; }
    partial void OnOfferChanged(LauncherRelease? value) => OnPropertyChanged(nameof(OfferText));

    public IAsyncRelayCommand ChooseLauncherCommand => main.ChooseLauncherCommand;

    [RelayCommand]
    private Task FindLauncher() => Web(async () => Offer = await main.Services.Download.Latest());

    [RelayCommand]
    private Task DownloadLauncher() => Web(async () =>
    {
        if (Offer is not { } offer) return;
        var program = await main.Services.Download.Install(offer, DownloadFolder);
        main.Remember(s => s with { LauncherPath = program });
        Offer = null;
        main.Refresh();
        main.Notice = new Notice("The launcher is ready. Press Install REPENTOGON next.");
    });

    private async Task Web(Func<Task> work)
    {
        if (IsDownloading) return;
        IsDownloading = true;
        try { await work(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { main.Notice = new Notice(e.Message); }
        finally { IsDownloading = false; }
    }

    public string UpdateText => Install is null ? "Install REPENTOGON" : "Update or repair";

    internal void Update()
    {
        if (main.Paths is not { } paths) return;
        HasLauncher = File.Exists(main.Settings.LauncherPath);
        Install = Repentogon.Installed(paths, main.Settings.LauncherPath);
        HasLauncherOptions = Repentogon.HasFile(paths, OptionOwner.Launcher);
        HasGameOptions = Repentogon.HasFile(paths, OptionOwner.Game);
        LuaMemory = Repentogon.LuaMemory(paths) is { } size ? new MemoryChoice(size) : null;
        MemoryChoice[] usual = [new("512M"), new("1024M"), new("2048M")];
        LuaMemories = LuaMemory is null || usual.Contains(LuaMemory) ? usual : [LuaMemory, .. usual];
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
    private void OpenLauncher()
    {
        if (StealthIsOn()) return;
        Start((_, launcher) => new LaunchPlan(launcher, [], null), "Opening the launcher.");
    }

    [RelayCommand]
    private void UpdateLauncher()
    {
        if (StealthIsOn()) return;
        Start((_, launcher) => new LaunchPlan(launcher, ["--check-self-update"], null), "The launcher looks for a new version of itself and asks you in its own window.");
    }

    [RelayCommand]
    private void OpenLogs() => main.Try(() => main.Services.Dialogs.Open(Path.GetDirectoryName(main.Settings.LauncherPath ?? "") ?? ""));

    [RelayCommand]
    private void OpenRepentogonLogs() { if (main.Paths is { } paths) main.Try(() => main.Services.Dialogs.Open(Path.Combine(paths.GameDir, "Repentogon"))); }

    /// <summary>With that switch on, the launcher would start Isaac by itself, without the check for a saved run.</summary>
    private bool StealthIsOn()
    {
        if (LauncherOptions.FirstOrDefault(o => o.Option.Key == "StealthMode") is not { IsOn: true } row || !HasLauncherOptions) return false;
        main.Notice = new Notice($"Turn off \"{row.Title}\" first. With it on, the launcher starts Isaac straight away.");
        return true;
    }

    [RelayCommand]
    private void UpdateRepentogon()
    {
        if (main.Services.Process.IsRunning()) { main.Notice = new Notice("Close Isaac first."); return; }
        if (!StealthIsOn() && Start(GameLauncher.Update, "Installing REPENTOGON. This can take a few minutes.")) main.Launch.Begin(update: true);
    }

    private bool Start(Func<GamePaths, string, LaunchPlan> plan, string done)
    {
        if (main.Paths is not { } paths || main.LauncherIsOpen() || !main.HasLauncher()) return false;
        if (!main.Try(() => main.Services.Start(plan(paths, main.Settings.LauncherPath!)))) return false;
        main.Notice = new Notice(done);
        return true;
    }
}
