using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using BasementKeeper.Core;
using Steamworks;
using Steamworks.Ugc;

namespace BasementKeeper.App.Steam;

internal sealed record SteamRequest(string Do, string Text = "", WorkshopSort Sort = WorkshopSort.Popular, int Page = 1, string[]? Ids = null, bool On = false);
internal sealed record SteamReply(string? Problem = null, WorkshopPage? Found = null, Dictionary<string, RequiredItem[]>? Needs = null);

/// <summary>
/// Runs as a second process ("--steam") that talks to Steam as Isaac. Steam counts Isaac as running for as long as such a process lives,
/// so the app itself never does this. Reads one request per line and ends when its input closes.
/// </summary>
internal static partial class SteamWorker
{
    internal const string Argument = "--steam", Mark = "@BK ";

    public static async Task Run()
    {
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        string? problem = null;
        try { SteamClient.Init(uint.Parse(GameLocator.AppId), true); }
        catch (Exception) { problem = "Steam can't be reached. Start Steam, sign in, and try again."; }
        try
        {
            while (await input.ReadLineAsync() is { } line)
            {
                SteamReply reply;
                try { reply = problem is not null ? new(problem) : await Answer(JsonSerializer.Deserialize<SteamRequest>(line)!); }
                catch (Exception e) { reply = new($"Steam didn't answer as expected: {e.Message}"); }
                await output.WriteLineAsync(Mark + JsonSerializer.Serialize(reply));
                if (problem is not null) return;
            }
        }
        finally { if (problem is null) SteamClient.Shutdown(); }
    }

    private static async Task<SteamReply> Answer(SteamRequest request)
    {
        switch (request.Do)
        {
            case "search":
                var query = request.Sort switch
                {
                    WorkshopSort.Newest => Query.Items.RankedByPublicationDate(),
                    WorkshopSort.Trending => Query.Items.RankedByTrend().WithTrendDays(30),
                    _ => Query.Items.RankedByTotalUniqueSubscriptions(),
                };
                if (request is { Text.Length: > 0, Sort: WorkshopSort.Best }) query = Query.Items.RankedByTextSearch();
                if (request.Text.Length > 0) query = query.WhereSearchText(request.Text);
                if (await query.GetPageAsync(request.Page) is not { } page) return new("Steam didn't answer. Try again.");
                return new(Found: new WorkshopPage([.. page.Entries.Select(i => new WorkshopItem(i.Id.ToString(), i.Title, i.PreviewImageUrl, i.IsSubscribed, i.VotesUp))], page.TotalCount));
            case "subscribe":
                var item = new Item(ulong.Parse(request.Ids![0]));
                return await (request.On ? item.Subscribe() : item.Unsubscribe()) ? new() : new("Steam refused that. Try it on the mod's Steam page.");
            case "needs":
                var needs = await Needs([.. request.Ids!.Select(ulong.Parse)]);
                var titles = new Dictionary<ulong, string>();
                foreach (var part in needs.Values.SelectMany(n => n).Distinct().Chunk(50))
                    if (await Query.Items.WithFileId([.. part.Select(id => (Steamworks.Data.PublishedFileId)id)]).GetPageAsync(1) is { } found)
                        foreach (var entry in found.Entries) titles[entry.Id] = entry.Title;
                return new(Needs: needs.ToDictionary(n => n.Key.ToString(), n => n.Value.Select(id => new RequiredItem(id.ToString(), titles.GetValueOrDefault(id, ""))).ToArray()));
            default: return new("Unknown request.");
        }
    }

    /// <summary>The library doesn't offer required items, so this asks Steam's own functions.</summary>
    private static async Task<Dictionary<ulong, ulong[]>> Needs(ulong[] ids)
    {
        var (ugc, utils, all) = (Ugc(), Utils(), new Dictionary<ulong, ulong[]>());
        foreach (var part in ids.Chunk(50))
        {
            var query = CreateQuery(ugc, part, (uint)part.Length);
            try
            {
                ReturnChildren(ugc, query, true);
                var call = Send(ugc, query);
                for (var tries = 0; !IsDone(utils, call, out _); tries++)
                {
                    if (tries > 750) throw new TimeoutException("it took too long");
                    await Task.Delay(20);
                }
                var (details, children) = (new byte[16384], new ulong[200]);
                for (uint i = 0; i < part.Length && Result(ugc, query, i, details); i++)
                {
                    if (BitConverter.ToInt32(details, 8) != 1) continue;   // removed or hidden, so nothing is known
                    Array.Clear(children);
                    Children(ugc, query, i, children, (uint)children.Length);
                    all[BitConverter.ToUInt64(details)] = [.. children.Where(c => c != 0)];
                }
            }
            finally { Release(ugc, query); }
        }
        return all;
    }

    // These two names carry the version of the interface, and belong to the steam_api64.dll that comes with the package.
    private const string Dll = "steam_api64";
    [LibraryImport(Dll, EntryPoint = "SteamAPI_SteamUGC_v014")] private static partial IntPtr Ugc();
    [LibraryImport(Dll, EntryPoint = "SteamAPI_SteamUtils_v009")] private static partial IntPtr Utils();
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_CreateQueryUGCDetailsRequest")] private static partial ulong CreateQuery(IntPtr ugc, [In] ulong[] ids, uint count);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_SetReturnChildren")] [return: MarshalAs(UnmanagedType.I1)] private static partial bool ReturnChildren(IntPtr ugc, ulong query, [MarshalAs(UnmanagedType.I1)] bool on);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_SendQueryUGCRequest")] private static partial ulong Send(IntPtr ugc, ulong query);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUtils_IsAPICallCompleted")] [return: MarshalAs(UnmanagedType.I1)] private static partial bool IsDone(IntPtr utils, ulong call, [MarshalAs(UnmanagedType.I1)] out bool failed);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_GetQueryUGCResult")] [return: MarshalAs(UnmanagedType.I1)] private static partial bool Result(IntPtr ugc, ulong query, uint index, [Out] byte[] details);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_GetQueryUGCChildren")] [return: MarshalAs(UnmanagedType.I1)] private static partial bool Children(IntPtr ugc, ulong query, uint index, [In, Out] ulong[] children, uint max);
    [LibraryImport(Dll, EntryPoint = "SteamAPI_ISteamUGC_ReleaseQueryUGCRequest")] [return: MarshalAs(UnmanagedType.I1)] private static partial bool Release(IntPtr ugc, ulong query);
}
