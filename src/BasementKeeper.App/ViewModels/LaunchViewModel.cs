using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BasementKeeper.App.ViewModels;

/// <summary>Follows the hidden launcher, so this window can say what it is doing.</summary>
public sealed partial class LaunchViewModel(MainViewModel main) : ObservableObject
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20), Long = TimeSpan.FromSeconds(60);
    private DateTimeOffset started;
    private DateTimeOffset changed;
    private LaunchProgress? last;
    private bool updating;

    /// <summary>Null when nothing is going on.</summary>
    [ObservableProperty] public partial string? Text { get; private set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    partial void OnIsBusyChanged(bool value) => main.BusyChanged();

    internal void Begin(bool update)
    {
        (started, changed, last, updating, IsBusy) = (main.Services.Clock.GetUtcNow(), main.Services.Clock.GetUtcNow(), null, update, true);
        Text = Say(LaunchStep.Opening);
    }

    /// <summary>Called on a timer.</summary>
    internal void Check()
    {
        if (!IsBusy) { Text = main.IsGameRunning ? "Isaac is running" : null; return; }
        var now = main.Services.Clock.GetUtcNow();
        var progress = main.Settings.LauncherPath is { } path ? LauncherLog.Read(Path.Combine(Path.GetDirectoryName(path)!, "launcher.log"), started) : null;
        if (progress?.Step != last?.Step || progress?.UpdatedMods.Count != last?.UpdatedMods.Count) changed = now;
        last = progress;
        var open = main.Services.Launcher.IsRunning();

        if (updating) { CheckUpdate(progress, open, now); return; }
        if (main.IsGameRunning || progress?.Step is LaunchStep.Running or LaunchStep.Closed)
        {
            End();
            var mods = progress?.UpdatedMods ?? [];
            if (progress is { Step: LaunchStep.Closed, ExitCode: not (0 or null) }) main.Notice = new Notice("Isaac stopped with an error. Diagnose may know more.");
            else if (mods.Count > 0) main.Notice = new Notice(mods.Count == 1 ? $"{mods[0]} was updated." : $"{mods.Count} mods were updated: {string.Join(", ", mods.Take(4))}{(mods.Count > 4 ? " and more" : "")}.");
        }
        else if (progress is { Step: LaunchStep.Failed } && (!open || now - changed > Patience)) { End(); main.Notice = new Notice($"Isaac didn't start. The launcher says: {progress.Problem}"); }
        else if (!open && now - started > Patience) { End(); main.Notice = new Notice("The launcher closed before Isaac started. Try again, or open the launcher on the REPENTOGON page."); }
        else Text = now - changed > Long ? "The launcher is waiting. Look at its window." : Say(progress?.Step ?? LaunchStep.Opening);
    }

    private void CheckUpdate(LaunchProgress? progress, bool open, DateTimeOffset now)
    {
        if (progress?.Step == LaunchStep.Installed && !open)
        {
            End();
            main.Refresh();
            main.Notice = new Notice("REPENTOGON is installed.");
        }
        else if (progress?.Step == LaunchStep.Installed) { Text = "Finishing"; main.Services.CloseLauncher(); }   // it would wait in its own window now
        else if (progress is { Step: LaunchStep.Failed } && (!open || now - changed > Patience)) { End(); main.Notice = new Notice($"REPENTOGON wasn't installed. The launcher says: {progress.Problem}"); }
        else if (!open && now - started > Patience) { End(); main.Notice = new Notice("The launcher closed before it was done. REPENTOGON may not be installed."); }
        else Text = now - changed > Long && progress?.Step != LaunchStep.Installing ? "The launcher is waiting. Look at its window." : Say(progress?.Step ?? LaunchStep.Opening);
    }

    private void End() { IsBusy = false; Text = main.IsGameRunning ? "Isaac is running" : null; }

    private static string Say(LaunchStep step) => step switch
    {
        LaunchStep.Checking => "Checking REPENTOGON",
        LaunchStep.Installing => "Downloading REPENTOGON",
        LaunchStep.Installed => "REPENTOGON is ready",
        LaunchStep.Mods => "Updating mods",
        LaunchStep.Starting => "Starting Isaac",
        _ => "Opening the launcher",
    };
}
