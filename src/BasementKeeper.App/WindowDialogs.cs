using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App;

public sealed class WindowDialogs(Window window) : IDialogs
{
    public async Task<string?> PickFolder(string title)
    {
        var picked = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickProgram(string title)
    {
        var picked = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [new FilePickerFileType("Programs") { Patterns = ["*.exe"] }],
        });
        return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
    }

    public Task CopyText(string text) => window.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;

    public void Open(string target)
    {
        if (!target.StartsWith("steam://url/", StringComparison.Ordinal) && !target.StartsWith(Updates.Page + "/", StringComparison.Ordinal) && !Directory.Exists(target))
            throw new IOException("There is nothing to open there.");
        using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }
}
