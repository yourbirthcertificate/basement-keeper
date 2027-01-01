namespace BasementKeeper.Core;

/// <param name="Title">Empty if it is no longer on Steam.</param>
public sealed record RequiredItem(string Id, string Title);
public sealed record RequirementEntry(IReadOnlyList<RequiredItem> Items, DateTimeOffset Checked);

/// <summary>The "required items" of mods, as Steam last gave them.</summary>
public sealed class SteamRequirements(string dataDir, TimeProvider clock)
{
    public const string RepentogonId = "3127536138";
    private readonly string file = Path.Combine(dataDir, "requirements.json");
    private Dictionary<string, RequirementEntry>? known;
    private Dictionary<string, RequirementEntry> Known => known ??= JsonFile.Load<Dictionary<string, RequirementEntry>>(file, []);

    /// <summary>Null if Steam was never asked about this mod.</summary>
    public IReadOnlyList<RequiredItem>? Of(Mod mod) => mod.WorkshopId is { } id && Known.TryGetValue(id, out var entry) ? entry.Items : null;

    public void Learn(IReadOnlyDictionary<string, IReadOnlyList<RequiredItem>> answers)
    {
        var next = new Dictionary<string, RequirementEntry>(Known);
        foreach (var (id, items) in answers) next[id] = new RequirementEntry(items, clock.GetUtcNow());
        JsonFile.Save(file, next);
        known = next;
    }
}
