using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class LauncherDownloadTests : IDisposable
{
    sealed class Web(Func<string, byte[]?> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) =>
            Task.FromResult(answer(request.RequestUri!.ToString()) is { } body ? new HttpResponseMessage { Content = new ByteArrayContent(body) } : new HttpResponseMessage(HttpStatusCode.Forbidden));
    }

    const string Zip = "https://github.com/TeamREPENTOGON/Launcher/releases/download/v1/REPENTOGONLauncher.zip";
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();
    string Target => Path.Combine(game.Root, "data", "launcher");

    static byte[] Pack(params string[] names)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true)) foreach (var name in names) { using var e = zip.CreateEntry(name).Open(); e.WriteByte(1); }
        return stream.ToArray();
    }
    static LauncherDownload From(byte[] zip, string? digest = null, string url = Zip) => new(new HttpClient(new Web(u => u == url ? zip :
        u == "https://api.github.com/repos/TeamREPENTOGON/Launcher/releases/latest" ? System.Text.Encoding.UTF8.GetBytes(
            $$"""{"tag_name":"v1","assets":[{"name":"hash.txt","size":64},{"name":"REPENTOGONLauncher.zip","size":{{zip.Length}},"digest":"sha256:{{digest ?? Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant()}}","browser_download_url":"{{url}}"}]}""") : null)));

    [Fact]
    public async Task Gets_the_official_launcher()
    {
        var web = From(Pack("REPENTOGONLauncher.exe", "launcher-data/x.dll"));
        var release = await web.Latest();
        Assert.Equal("v1", release.Version);
        var exe = await web.Install(release, Target);
        Assert.Equal(Path.Combine(Target, "REPENTOGONLauncher.exe"), exe);
        Assert.True(File.Exists(exe)); Assert.True(File.Exists(Path.Combine(Target, "launcher-data", "x.dll")));
    }

    [Fact]
    public async Task Refuses_anything_that_is_not_exactly_it()
    {
        var wrong = From(Pack("REPENTOGONLauncher.exe"), digest: new string('0', 64));
        Assert.Contains("damaged", (await Assert.ThrowsAsync<IOException>(async () => await wrong.Install(await wrong.Latest(), Target))).Message);
        await Assert.ThrowsAsync<IOException>(() => From(Pack("a"), url: "https://example.com/REPENTOGONLauncher.zip").Latest());
        var empty = From(Pack("readme.txt"));
        await Assert.ThrowsAsync<IOException>(async () => await empty.Install(await empty.Latest(), Target));
        var evil = From(Pack("REPENTOGONLauncher.exe", "../../evil.txt"));
        await Assert.ThrowsAsync<IOException>(async () => await evil.Install(await evil.Latest(), Target));
        Assert.False(Directory.Exists(Target)); Assert.Empty(Directory.GetFiles(game.Root, "evil.txt", SearchOption.AllDirectories));
        await Assert.ThrowsAsync<IOException>(() => new LauncherDownload(new HttpClient(new Web(_ => null))).Latest());   // offline or too many requests
    }
}
