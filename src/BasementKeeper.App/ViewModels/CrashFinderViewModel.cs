using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public enum SuspectState { Cleared, Testing, Waiting }

public sealed partial class CrashFinderViewModel(MainViewModel main) : ObservableObject
{
    internal const string Busy = "The crash finder is running, so mods can't be changed. Finish or stop it on the Diagnose page first.";
    private readonly CrashFinder finder = new(main.Services.DataDir, main.Toggler, main.ModsPage.Needs);
    private CrashHunt? Hunt => finder.Hunt;
    private int On => main.Mods.Count(m => m.Enabled);

    public bool IsIdle => Hunt is null;
    public bool IsTesting => Hunt is { Found: false };
    public bool IsFound => Hunt is { Found: true };
    public bool CanStart => On > 1;
    public string Intro => "Use this when Isaac crashes and the log doesn't say why. It turns off half your mods, you play, and you say if it still broke. " +
        (CanStart ? $"With {On} mods on, it takes about {CrashFinder.Rounds(On)} {(CrashFinder.Rounds(On) == 1 ? "round" : "rounds")}. " : "") + "Your setup comes back when you finish or stop.";

    public string? Title => Hunt switch
    {
        null => null,
        { Found: true } h => main.Mods.FirstOrDefault(m => m.Folder.Equals(h.Suspects[0], StringComparison.OrdinalIgnoreCase))?.DisplayName ?? h.Suspects[0],
        var h => $"Round {h.Round}",
    };

    public string? Text => Hunt switch
    {
        null => null,
        { Found: true, Broke: 0 } => "This is the last mod left, but Isaac never broke during the search, so it's only a weak guess. The crash may need two mods together, or come at random. This mod is off now and the rest is back on. Play to see if that helps.",
        { Found: true } h => $"This is the mod left after {h.Round - 1} {(h.Round == 2 ? "round" : "rounds")}. It is off now and the rest is back on. Play once to confirm it.",
        var h => $"{h.Suspects.Intersect(h.Testing, StringComparer.OrdinalIgnoreCase).Count()} of {h.Suspects.Count} suspects are on. Start Isaac and try to make it break.",
    };

    /// <summary>One square for each mod, in the order they are tried.</summary>
    public IReadOnlyList<SuspectState> Squares => Hunt is not { } h ? [] : [.. h.Original.Select(f =>
        !h.Suspects.Contains(f, StringComparer.OrdinalIgnoreCase) ? SuspectState.Cleared : h.Testing.Contains(f, StringComparer.OrdinalIgnoreCase) ? SuspectState.Testing : SuspectState.Waiting)];

    internal void Update() => OnPropertyChanged("");

    [RelayCommand]
    private void Start() => Do(() => finder.Start(main.Mods), null);
    [RelayCommand]
    private void Broke() => Answer(true);
    [RelayCommand]
    private void Fine() => Answer(false);
    [RelayCommand]
    private void PutBack() => Do(() => finder.Stop(main.Mods, putBack: true), "Your mods are back as they were.");
    [RelayCommand]
    private void KeepOff() => Do(() => finder.Stop(main.Mods, putBack: false), $"{Title} stays off. The rest is as it was.");

    private void Answer(bool broke)
    {
        Do(() => finder.Answer(main.Mods, broke), null);
        if (IsIdle && main.Notice is null) main.Notice = new Notice("The mods it was looking at are gone. Your setup is back as it was.");
    }

    private void Do(Action step, string? done)
    {
        main.Refresh();          // mods may have been added or removed since
        main.Notice = null;      // an older Undo would mix up the search
        var worked = main.Try(step);
        main.Refresh();
        if (worked && done is not null) main.Notice = new Notice(done);
    }
}
