using System.Diagnostics;

namespace BasementKeeper.Core;

public interface IGameProcess { bool IsRunning(); }

/// <param name="name">Without ".exe".</param>
public sealed class RunningProcess(string name) : IGameProcess
{
    public bool IsRunning()
    {
        var found = Process.GetProcessesByName(name);
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }
}

public sealed class GameRunningException(string message = "Close Isaac first. Nothing was changed.") : Exception(message);

/// <summary>Every write to the game's files asks this first.</summary>
public sealed class WriteGuard(IGameProcess game)
{
    public void ThrowIfRunning() { if (game.IsRunning()) throw new GameRunningException(); }
}
