using System.Net;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public sealed record RequiredItem(string Id, string Title);
public sealed record RequirementEntry(IReadOnlyList<RequiredItem> Items, DateTimeOffset Checked);

/// <param name="Problem">Why it stopped early, or null.</param>
public sealed record RequirementCheck(int Checked, string? Problem);

/// <summary>"Required items" from the mods' public Workshop pages, kept on disk. Only asks Steam when told to.</summary>
public sealed partial class SteamRequirements(string dataDir, HttpClient http, TimeProvider clock)
{
    public const string RepentogonId = "3127536138";
    private readonly string file = Path.Combine(dataDir, "requirements.json");
    private Dictionary<string, RequirementEntry>? known;

    [GeneratedRegex("""<a\s[^>]*?filedetails/\?id=(\d+)[^>]*>\s*<div class="requiredItem">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Item();

    private Dictionary<string, RequirementEntry> Known => known ??= JsonFile.Load<Dictionary<string, RequirementEntry>>(file, []);

    /// <summary>Null if Steam was never asked about this mod.</summary>
    public IReadOnlyList<RequiredItem>? Of(Mod mod) => mod.WorkshopId is { } id && Known.TryGetValue(id, out var entry) ? entry.Items : null;

    /// <summary>Null if this isn't a Workshop item's page.</summary>
    public static IReadOnlyList<RequiredItem>? Parse(string html)
    {
        if (!html.Contains("workshopItemTitle", StringComparison.Ordinal)) return null;
        var from = html.IndexOf("id=\"RequiredItems\"", StringComparison.Ordinal);
        if (from < 0) return [];
        var items = new List<RequiredItem>();
        // The items follow each other directly. The first other element ends the list.
        for (var match = Item().Match(html, from); match.Success; match = Item().Match(html, match.Index + match.Length))
            items.Add(new RequiredItem(match.Groups[1].Value, WebUtility.HtmlDecode(match.Groups[2].Value).Trim()));
        return items;
    }

    public async Task<RequirementCheck> Check(IReadOnlyList<Mod> mods, Action<int>? progress, CancellationToken stop)
    {
        var ids = mods.Select(m => m.WorkshopId).OfType<string>().Where(id => id.Length > 0 && id.All(char.IsAsciiDigit)).Distinct().ToList();
        var fresh = new Dictionary<string, RequirementEntry>(Known);
        string? problem = null;
        var done = 0;
        using var halt = CancellationTokenSource.CreateLinkedTokenSource(stop);
        await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (id, _) =>
        {
            if (halt.IsCancellationRequested) return;
            try
            {
                using var answer = await http.GetAsync($"https://steamcommunity.com/sharedfiles/filedetails/?id={id}&l=english", halt.Token);
                answer.EnsureSuccessStatusCode();
                if (Parse(await answer.Content.ReadAsStringAsync(halt.Token)) is { } items)
                    lock (fresh) fresh[id] = new RequirementEntry(items, clock.GetUtcNow());
                var count = Interlocked.Increment(ref done);
                progress?.Invoke(count);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                if (!halt.IsCancellationRequested)
                {
                    problem = e is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } ? "Steam asks to slow down. Try again in a few minutes." : "Steam can't be reached right now.";
                    halt.Cancel();
                }
            }
        });
        JsonFile.Save(file, fresh);
        known = fresh;
        return new RequirementCheck(done, problem);
    }
}
