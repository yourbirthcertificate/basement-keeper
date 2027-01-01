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

/// <param name="Locate">Checks the given game folder, or searches Steam when it is null.</param>
public sealed record AppServices(string DataDir, Func<string?, GamePaths?> Locate, IGameProcess Process,
    TimeProvider Clock, Action<LaunchPlan> Start, IDialogs Dialogs);

/// <summary>One short message at the bottom of the window.</summary>
public sealed record Notice(string Text, Action? Undo = null)
{
    public bool CanUndo => Undo is not null;
}
