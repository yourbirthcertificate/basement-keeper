using System.Net;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public sealed record RequiredItem(string Id, string Title);
public sealed record RequirementEntry(IReadOnlyList<RequiredItem> Items, DateTimeOffset Checked);

/// <param name="Problem">Why it stopped early, or null.</param>
public sealed record RequirementCheck(int Checked, string? Problem);

/// <summary>"Required items" from the mods' public Workshop pages, kept on disk. Only asks Steam when told to.</summary>
public sealed partial class SteamRequirements(string dataDir, HttpClient http, TimeProvider clock, TimeSpan pause)
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromDays(7);
    private const int RestFactor = 25, MostRests = 6;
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

    /// <summary>The mods to ask about: never asked first, in the given order, then answers older than a week.</summary>
    public IReadOnlyList<Mod> Waiting(IEnumerable<Mod> mods) =>
        [.. mods.Where(m => m.WorkshopId is { Length: > 0 } id && id.All(char.IsAsciiDigit)).DistinctBy(m => m.WorkshopId)
            .Where(m => !Known.TryGetValue(m.WorkshopId!, out var e) || clock.GetUtcNow() - e.Checked > FreshFor).OrderBy(m => Known.ContainsKey(m.WorkshopId!))];

    /// <summary>Asks one page at a time, because Steam refuses after about 20 quick ones. Then it rests and goes on. Every answer is saved at once.</summary>
    /// <param name="progress">Gets how many are done, and whether it is resting.</param>
    public async Task<RequirementCheck> Check(IReadOnlyList<Mod> waiting, Action<int, bool>? progress, CancellationToken stop)
    {
        var (done, refused) = (0, 0);
        while (done < waiting.Count)
        {
            var mod = waiting[done];
            try
            {
                if (done > 0 && refused == 0) await Task.Delay(pause, clock, stop);
                using var answer = await http.GetAsync($"https://steamcommunity.com/sharedfiles/filedetails/?id={mod.WorkshopId}&l=english", stop);
                if (answer.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    if (++refused > MostRests) return new RequirementCheck(done, "Steam keeps asking to slow down. Press the button again later to go on.");
                    progress?.Invoke(done, true);
                    var asked = answer.Headers.RetryAfter?.Delta ?? TimeSpan.Zero;
                    await Task.Delay(asked > pause * RestFactor ? asked : pause * RestFactor, clock, stop);
                    continue;
                }
                answer.EnsureSuccessStatusCode();
                refused = 0;
                // A page that isn't an item means it was removed from the Workshop, so nothing is known to be required.
                var items = Parse(await answer.Content.ReadAsStringAsync(stop)) ?? [];
                var next = new Dictionary<string, RequirementEntry>(Known) { [mod.WorkshopId!] = new(items, clock.GetUtcNow()) };
                JsonFile.Save(file, next);
                known = next;
                done++;
                progress?.Invoke(done, false);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return new RequirementCheck(done, null); }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                return new RequirementCheck(done, "Steam can't be reached right now.");
            }
        }
        return new RequirementCheck(done, null);
    }
}
