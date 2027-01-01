using BasementKeeper.Core;

namespace BasementKeeper.App.ViewModels;

public interface IDialogs
{
    Task<string?> PickFolder(string title);
    Task<string?> PickProgram(string title);
    Task CopyText(string text);
    /// <summary>Opens a folder in Explorer or a steam:// link in Steam.</summary>
    void Open(string target);
}

/// <param name="CloseLauncher">Asks the launcher's window to close.</param>
/// <param name="InBackground">Runs the first action off the UI thread, then the second one on it.</param>
/// <param name="Locate">Checks the given game folder, or searches Steam when it is null.</param>
public sealed record AppServices(string DataDir, Func<string?, GamePaths?> Locate, IGameProcess Process, IGameProcess Launcher,
    TimeProvider Clock, Action<LaunchPlan> Start, IDialogs Dialogs, IWorkshop Workshop, Action<Action, Action> InBackground,
    Action CloseLauncher, ILauncherDownload Download, IUpdates Updates);

/// <summary>Shown before Play when a saved run doesn't fit the mods of now.</summary>
/// <param name="CanPutBack">False if only the load order changed.</param>
public sealed record RunWarning(string Title, string Text, bool CanPutBack);

/// <summary>One short message at the bottom of the window.</summary>
public sealed record Notice(string Text, Action? Undo = null)
{
    public bool CanUndo => Undo is not null;
}
