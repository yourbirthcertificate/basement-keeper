using System.Reflection;
using Velopack;
using Velopack.Sources;

namespace BasementKeeper.App;

public interface IUpdates
{
    /// <summary>False for a copy that wasn't made by the installer or the portable zip.</summary>
    bool CanUpdate { get; }
    /// <summary>The newer version, or null. Throws IOException if it can't tell.</summary>
    Task<string?> Check();
    Task Download(Action<int> progress);
    /// <summary>Closes the app, puts the new version in place and opens it again.</summary>
    void Restart();
}

/// <summary>Gets new versions from the project's GitHub releases. Velopack checks each download and swaps the files.</summary>
public sealed class Updates : IUpdates
{
    public const string Page = "https://github.com/yourbirthcertificate/basement-keeper";
    private readonly UpdateManager manager;
    private UpdateInfo? found;

    public Updates()
    {
        // Another place can only be set when the app is built, to try an update before it is published.
        var source = typeof(Updates).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateSource")?.Value;
        manager = string.IsNullOrEmpty(source) ? new UpdateManager(new GithubSource(Page, null, prerelease: false)) : new UpdateManager(source);
    }

    public bool CanUpdate => manager.IsInstalled;

    public async Task<string?> Check()
    {
        found = await Try(manager.CheckForUpdatesAsync, "GitHub couldn't be reached. Check your connection, or try again later.");
        return found?.TargetFullRelease.Version.ToString();
    }

    public async Task Download(Action<int> progress)
    {
        if (found is not { } update) throw new IOException("Look for updates again first.");
        await Try(async () => { await manager.DownloadUpdatesAsync(update, progress); return true; }, "The download stopped. Nothing was changed, so you can try again.");
    }

    public void Restart() { if (found is { } update) manager.ApplyUpdatesAndRestart(update); }

    private static async Task<T> Try<T>(Func<Task<T>> work, string problem)
    {
        // Velopack has many kinds of errors, and none of them should close the app.
        try { return await Task.Run(work); }
        catch (Exception e) { throw new IOException(problem, e); }
    }
}
