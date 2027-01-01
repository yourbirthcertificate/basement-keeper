namespace BasementKeeper.Core;

/// <param name="Order">Mod folders in load order. Stored now, used once the app can sort.</param>
public sealed record Profile(string Name, IReadOnlyList<string> EnabledFolders, IReadOnlyList<string> Order, LaunchMode Mode);

public sealed record ApplyResult(int TurnedOn, int TurnedOff, IReadOnlyList<string> Missing);

public sealed class ProfileStore(string dataDir, ModToggler toggler)
{
    private readonly string file = Path.Combine(dataDir, "profiles.json");

    /// <summary>Where a damaged profiles file was moved to, if that happened.</summary>
    public string? DamagedCopy { get; private set; }

    public IReadOnlyList<Profile> All() => JsonFile.Load<List<Profile>>(file, [], copy => DamagedCopy = copy);

    public void Save(Profile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.Name);
        JsonFile.Save(file, Without(profile.Name).Append(profile).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public void Delete(string name) => JsonFile.Save(file, Without(name).ToList());

    public ApplyResult Apply(Profile profile, IReadOnlyList<Mod> installed)
    {
        var wanted = profile.EnabledFolders.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changes = installed.Where(m => m.Enabled != wanted.Contains(m.Folder)).ToDictionary(m => m, m => !m.Enabled);
        toggler.SetMany(changes);
        wanted.ExceptWith(installed.Select(m => m.Folder));
        return new ApplyResult(changes.Values.Count(on => on), changes.Values.Count(on => !on), [.. wanted.Order()]);
    }

    private IEnumerable<Profile> Without(string name) => All().Where(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
