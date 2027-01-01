using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using BasementKeeper.Core;

namespace BasementKeeper.App.Steam;

/// <summary>Sends requests to a <see cref="SteamWorker"/>, which is started when needed and closed after half a minute without one.</summary>
/// <param name="program">This app.</param>
public sealed class SteamWorkshop(string program) : IWorkshop, IDisposable
{
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(30), Patience = TimeSpan.FromSeconds(25);
    private readonly SemaphoreSlim turn = new(1, 1);
    private readonly Lock gate = new();
    private Process? worker;
    private Timer? idle;

    public async Task<WorkshopPage> Search(string text, WorkshopSort sort, int page) =>
        (await Ask(new("search", text, sort, page))).Found ?? throw new WorkshopException("Steam didn't answer. Try again.");

    public Task SetSubscribed(string id, bool on) => Ask(new("subscribe", Ids: [id], On: on));

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<RequiredItem>>> Requirements(IReadOnlyList<string> ids) =>
        (await Ask(new("needs", Ids: [.. ids]))).Needs?.ToDictionary(n => n.Key, n => (IReadOnlyList<RequiredItem>)n.Value) ?? [];

    private async Task<SteamReply> Ask(SteamRequest request)
    {
        await turn.WaitAsync();
        Process? asked = null;
        try
        {
            idle?.Change(Timeout.Infinite, Timeout.Infinite);
            asked = Worker();
            using var stop = new CancellationTokenSource(Patience);
            await asked.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request).AsMemory(), stop.Token);
            while (await asked.StandardOutput.ReadLineAsync(stop.Token) is { } line)
            {
                if (!line.StartsWith(SteamWorker.Mark, StringComparison.Ordinal)) continue;   // Steam's library prints its own messages
                var reply = JsonSerializer.Deserialize<SteamReply>(line[SteamWorker.Mark.Length..])!;
                if (reply.Problem is null) return reply;
                throw new WorkshopException(reply.Problem);
            }
            throw new WorkshopException("The connection to Steam closed. Try again.");
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or Win32Exception or JsonException or InvalidOperationException or ObjectDisposedException)
        {
            Close();
            throw new WorkshopException(e is OperationCanceledException ? "Steam took too long to answer. Try again." : "The connection to Steam closed. Try again.");
        }
        finally
        {
            lock (gate) idle ??= new Timer(_ => Close());
            idle.Change(Idle, Timeout.InfiniteTimeSpan);
            turn.Release();
        }
    }

    private Process Worker()
    {
        lock (gate)
        {
            if (worker is { HasExited: false }) return worker;
            worker?.Dispose();
            var start = new ProcessStartInfo(program, [SteamWorker.Argument])
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true,
                StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(program)!,
            };
            return worker = Process.Start(start)!;
        }
    }

    public void Close()
    {
        Process? old;
        lock (gate) (old, worker) = (worker, null);
        if (old is null) return;
        try
        {
            old.StandardInput.Close();   // asks it to sign off from Steam
            if (!old.WaitForExit(3000)) old.Kill();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or Win32Exception) { }
        old.Dispose();
    }

    public void Dispose() { Close(); idle?.Dispose(); }
}
