using System.Globalization;
using System.Text.RegularExpressions;

namespace BasementKeeper.Core;

/// <param name="Original">The author's own name.</param>
/// <param name="Written">The last name this app gave it, or null.</param>
/// <param name="Spelling">How the file spelled the original name, so it can come back byte for byte.</param>
public sealed record NameEntry(string Original, string? Written, string? Spelling = null);

/// <param name="Order">Mod folders in the order the user last chose.</param>
public sealed record NameBook(Dictionary<string, NameEntry> Mods, List<string> Order);

public sealed record Rename(Mod Mod, string From, string To);

/// <summary>Isaac loads mods in order of the name in metadata.xml, so the order is set by numbering those names.</summary>
public sealed partial class LoadOrder
{
    private readonly WriteGuard guard;
    private readonly CommunityRules rules;
    private readonly string file;
    private NameBook? loaded;

    public LoadOrder(string dataDir, WriteGuard guard, CommunityRules rules)
    {
        (this.guard, this.rules, file) = (guard, rules, Path.Combine(dataDir, "names.json"));
    }

    private NameBook Book => loaded ??= Load();

    private NameBook Load()
    {
        var read = JsonFile.Load(file, new NameBook([], []));
        return new NameBook(new(read.Mods, StringComparer.OrdinalIgnoreCase), read.Order);
    }

    [GeneratedRegex(@"^\d{3,} ")]
    private static partial Regex Number();

    /// <summary>The order the game uses now.</summary>
    public static IReadOnlyList<Mod> Current(IEnumerable<Mod> mods) =>
        [.. mods.OrderBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.Folder, StringComparer.Ordinal)];

    public string OriginalName(Mod mod) =>
        Book.Mods.TryGetValue(mod.Folder, out var entry) && (mod.Name == entry.Written || mod.Name == entry.Original || IsNumbered(mod.Name, entry.Original)) ? entry.Original : mod.Name;

    private static bool IsNumbered(string name, string original) => Number().Match(name) is { Success: true } n && name[n.Length..] == ModScanner.CleanName(original);

    /// <summary>Shows the author's name instead of the numbered one.</summary>
    public IReadOnlyList<Mod> WithOwnNames(IReadOnlyList<Mod> mods) =>
        [.. mods.Select(m => m with { DisplayName = ModScanner.CleanName(OriginalName(m)) }).OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>The order the user chose last, with newer mods where the game puts them.</summary>
    public IReadOnlyList<Mod> Chosen(IReadOnlyList<Mod> mods) => Arrange(mods, Book.Order);

    public static IReadOnlyList<Mod> Arrange(IReadOnlyList<Mod> mods, IReadOnlyList<string> order)
    {
        var current = Current(mods);
        if (order.Count == 0) return current;
        var place = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in order) place.TryAdd(folder, place.Count);
        var isNew = current.Where(m => !place.ContainsKey(m.Folder)).ToLookup(m => string.CompareOrdinal(m.Name, "0") < 0);
        return [.. isNew[true], .. current.Where(m => place.ContainsKey(m.Folder)).OrderBy(m => place[m.Folder]), .. isNew[false]];
    }

    public bool CanMove(Mod mod) => mod.Problem is null && !rules.KeepsName(mod);

    /// <summary>True if the game would load the mods in another order.</summary>
    public bool Differs(IReadOnlyList<Mod> order) => !order.Where(CanMove).Select(m => m.Folder).SequenceEqual(Current(order).Where(CanMove).Select(m => m.Folder));

    /// <summary>Every name that has to change to get this order.</summary>
    public IReadOnlyList<Rename> Plan(IReadOnlyList<Mod> order)
    {
        var movable = order.Where(CanMove).ToList();
        var digits = Math.Max(3, movable.Count.ToString(CultureInfo.InvariantCulture).Length);
        return [.. movable.Select((m, i) => new Rename(m, m.Name, $"{(i + 1).ToString($"D{digits}", CultureInfo.InvariantCulture)} {ModScanner.CleanName(OriginalName(m))}")).Where(r => r.From != r.To)];
    }

    public IReadOnlyList<Rename> PlanOriginalNames(IReadOnlyList<Mod> mods) =>
        [.. mods.Where(CanMove).Select(m => new Rename(m, m.Name, OriginalName(m))).Where(r => r.From != r.To)];

    /// <summary>Forgets the chosen order and keeps what the game uses now.</summary>
    public void KeepCurrent(IReadOnlyList<Mod> mods) => Save(Book with { Order = [.. Current(mods).Select(m => m.Folder)] });

    /// <summary>Changes all the names, or puts back what was already changed and throws. Returns what undoes it.</summary>
    public Action Apply(IReadOnlyList<Rename> renames, IReadOnlyList<string> order)
    {
        guard.ThrowIfRunning();
        var before = Book;
        var names = new Dictionary<string, NameEntry>(Book.Mods, StringComparer.OrdinalIgnoreCase);
        foreach (var r in renames)
        {
            var original = OriginalName(r.Mod with { Name = r.From });
            var spelling = r.From == original ? MetadataName.Spelling(File.ReadAllBytes(MetadataOf(r.Mod))) : names.GetValueOrDefault(r.Mod.Folder)?.Spelling;
            names[r.Mod.Folder] = new NameEntry(original, r.To == original ? null : r.To, spelling);
        }
        Save(new NameBook(names, [.. order]));   // first, so the originals are safe whatever happens next

        var undo = new Stack<Action>();
        try
        {
            foreach (var r in renames)
            {
                guard.ThrowIfRunning();
                var path = MetadataOf(r.Mod);
                var old = File.ReadAllBytes(path);
                var next = MetadataName.Replace(old, r.To, names[r.Mod.Folder] is var entry && r.To == entry.Original ? entry.Spelling : null);
                SafeFile.WriteAllBytes(path, next);
                undo.Push(() => SafeFile.WriteAllBytes(path, old));
            }
        }
        catch
        {
            var failed = 0;
            foreach (var step in undo)
            {
                try { step(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; }
            }
            Save(Book with { Order = before.Order });
            if (failed > 0) throw new IOException($"The order couldn't be saved, and {failed} names couldn't be put back. The original names are safe in Backups.");
            throw;
        }
        return () => Apply([.. renames.Select(r => new Rename(r.Mod with { Name = r.To }, r.To, r.From))], before.Order);
    }

    private static string MetadataOf(Mod mod) => Path.Combine(mod.FullPath, "metadata.xml");

    private void Save(NameBook next) { JsonFile.Save(file, next); loaded = next; }
}
