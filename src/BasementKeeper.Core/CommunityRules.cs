using System.Text.Json;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

public sealed record ModRule(string? Id = null, string? Pattern = null, string? Tag = null, string? Name = null, string? Group = null,
    IReadOnlyList<string>? After = null, IReadOnlyList<string>? Before = null, IReadOnlyList<string>? Requires = null, bool KeepName = false);

/// <param name="Groups">Group name and when it loads. Lower loads earlier.</param>
/// <param name="Interchangeable">Workshop IDs where any one of a set will do.</param>
public sealed record CommunityRules(Dictionary<string, int> Groups, IReadOnlyList<ModRule> Mods, IReadOnlyList<IReadOnlyList<string>> Interchangeable)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The rules that come with the app.</summary>
    public static CommunityRules BuiltIn { get; } = Parse(new StreamReader(typeof(CommunityRules).Assembly.GetManifestResourceStream("rules.json")!).ReadToEnd());

    public static CommunityRules Parse(string json) => JsonSerializer.Deserialize<CommunityRules>(json, Options) ?? throw new JsonException("Empty rules.");

    /// <summary>Workshop ID first, then folder pattern, then tag.</summary>
    public ModRule? For(Mod mod) =>
        Mods.FirstOrDefault(r => r.Id is not null && r.Id == mod.WorkshopId)
        ?? Mods.FirstOrDefault(r => r.Pattern is not null && Matches(mod.Folder, r.Pattern))
        ?? Mods.FirstOrDefault(r => r.Tag is not null && mod.Tags.Contains(r.Tag, StringComparer.OrdinalIgnoreCase));

    public bool KeepsName(Mod mod) => Mods.Any(r => r.KeepName && r.Id == mod.WorkshopId);

    /// <summary>Whether a mod with the first ID does the job of the second.</summary>
    public bool Covers(string? has, string needed) => has == needed || has is not null && Interchangeable.Any(set => set.Contains(has) && set.Contains(needed));

    private static bool Matches(string text, string pattern)
    {
        try { return Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50)); }
        catch (Exception e) when (e is ArgumentException or RegexMatchTimeoutException) { return false; }
    }
}
