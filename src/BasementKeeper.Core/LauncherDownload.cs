using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace BasementKeeper.Core;

public sealed record LauncherRelease(string Version, string Url, long Size, string Sha256);

public interface ILauncherDownload
{
    Task<LauncherRelease> Latest();
    /// <summary>Returns the launcher's program file.</summary>
    Task<string> Install(LauncherRelease release, string folder);
}

/// <summary>Gets the official REPENTOGON launcher from its GitHub page.</summary>
public sealed class LauncherDownload(HttpClient web) : ILauncherDownload
{
    private const string Project = "TeamREPENTOGON/Launcher", ZipName = "REPENTOGONLauncher.zip", Program = "REPENTOGONLauncher.exe";

    public async Task<LauncherRelease> Latest()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Project}/releases/latest");
            request.Headers.UserAgent.ParseAdd("BasementKeeper");   // GitHub refuses requests without one
            using var answer = (await web.SendAsync(request)).EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
            var zip = json.RootElement.GetProperty("assets").EnumerateArray().First(a => a.GetProperty("name").GetString() == ZipName);
            var (url, digest) = (zip.GetProperty("browser_download_url").GetString()!, zip.GetProperty("digest").GetString()!);
            if (!url.StartsWith($"https://github.com/{Project}/releases/download/", StringComparison.Ordinal) || !digest.StartsWith("sha256:", StringComparison.Ordinal))
                throw new IOException("GitHub gave an unexpected answer, so nothing was downloaded.");
            return new LauncherRelease(json.RootElement.GetProperty("tag_name").GetString()!, url, zip.GetProperty("size").GetInt64(), digest["sha256:".Length..]);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new IOException("The launcher's page on GitHub couldn't be read. Check your connection, or try again in an hour.", e);
        }
    }

    public async Task<string> Install(LauncherRelease release, string folder)
    {
        byte[] bytes;
        try { bytes = await web.GetByteArrayAsync(release.Url); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new IOException("The download stopped. Try again.", e); }
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("The download was damaged, so it wasn't used. Try again.");

        if (Directory.Exists(folder)) throw new IOException($"There is already something in {folder}.");
        var temp = $"{folder}.{Guid.NewGuid():N}";
        try
        {
            await Task.Run(() => { using var zip = new ZipArchive(new MemoryStream(bytes)); zip.ExtractToDirectory(temp); });
            if (!File.Exists(Path.Combine(temp, Program))) throw new IOException($"The download has no {Program} in it.");
            Directory.Move(temp, folder);
        }
        catch (InvalidDataException e) { throw new IOException("The download was damaged, so it wasn't used. Try again.", e); }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        return Path.Combine(folder, Program);
    }
}
