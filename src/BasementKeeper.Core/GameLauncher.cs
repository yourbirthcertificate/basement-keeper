using System.Diagnostics;

namespace BasementKeeper.Core;

public sealed record LaunchPlan(string FileName, IReadOnlyList<string> Arguments, string? Problem);

public static class GameLauncher
{
    /// <summary>REPENTOGON must go through its own launcher. Its patched game file must not be started directly.</summary>
    public static LaunchPlan Plan(GamePaths paths, LaunchMode mode, string? launcherPath)
    {
        if (mode == LaunchMode.Vanilla) return new LaunchPlan($"steam://rungameid/{GameLocator.AppId}", [], null);
        return File.Exists(launcherPath)
            // The last one skips a countdown. It is meant for room editors, which also want the game and no window.
            ? new LaunchPlan(launcherPath, [Isaac(paths), "--launch-mode=repentogon", "--stealth-mode", "--basement-renovator"], null)
            : new LaunchPlan("", [], "Choose where REPENTOGONLauncher.exe is.");
    }

    /// <summary>The launcher downloads and installs REPENTOGON again, also when it is up to date.</summary>
    public static LaunchPlan Update(GamePaths paths, string launcherPath) =>
        new(launcherPath, [Isaac(paths), "--launch-mode=repentogon", "--force-repentogon-update"], null);

    private static string Isaac(GamePaths paths) => $"--isaac={Path.Combine(paths.GameDir, "isaac-ng.exe")}";

    public static void Start(LaunchPlan plan, IGameProcess game)
    {
        if (plan.Problem is not null) throw new InvalidOperationException(plan.Problem);
        if (game.IsRunning()) throw new GameRunningException("Isaac is already running.");
        var start = new ProcessStartInfo(plan.FileName) { UseShellExecute = true };
        if (Path.IsPathRooted(plan.FileName)) start.WorkingDirectory = Path.GetDirectoryName(plan.FileName);
        foreach (var argument in plan.Arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start);
    }
}
