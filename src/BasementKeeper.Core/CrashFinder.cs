using System.Numerics;

namespace BasementKeeper.Core;

/// <param name="Original">The mods that were on before.</param>
/// <param name="Testing">The mods that are on for this round.</param>
/// <param name="Broke">How many rounds broke.</param>
public sealed record CrashHunt(IReadOnlyList<string> Original, IReadOnlyList<string> Suspects, IReadOnlyList<string> Testing, int Round, int Broke)
{
    public bool Found => Suspects.Count == 1;
}

/// <summary>Halves the mods that are on until one is left. Every step is on disk before a mod is switched, so the setup can always come back.</summary>
/// <param name="needs">Which of the given mods a mod can't run without.</param>
public sealed class CrashFinder(string dataDir, ModToggler toggler, Func<Mod, IReadOnlyList<Mod>, IEnumerable<Mod>> needs)
{
    private sealed record State(CrashHunt? Hunt);
    private readonly string file = Path.Combine(dataDir, "crash-finder.json");
    private State? state;
    private State Now => state ??= JsonFile.Load(file, new State(null));
    public CrashHunt? Hunt => Now.Hunt;

    public static int Rounds(int mods) => mods < 2 ? 0 : BitOperations.Log2((uint)mods - 1) + 1;

    public void Start(IReadOnlyList<Mod> mods)
    {
        if (Hunt is not null) throw new InvalidOperationException("It is already running.");
        var on = mods.Where(m => m.Enabled).Select(m => m.Folder).ToList();
        if (on.Count < 2) throw new InvalidDataException("Turn on at least two mods first.");
        Step(mods, new CrashHunt(on, on, [], 1, 0));
    }

    public void Answer(IReadOnlyList<Mod> mods, bool broke)
    {
        if (Hunt is not { Found: false } hunt) throw new InvalidOperationException("There is no round to answer.");
        var installed = Set(mods.Select(m => m.Folder));
        var tested = Set(hunt.Testing);
        var left = hunt.Suspects.Where(f => tested.Contains(f) == broke && installed.Contains(f)).ToList();
        if (left.Count == 0) { Stop(mods, putBack: true); return; }   // what it was after has been uninstalled
        Step(mods, hunt with { Suspects = left, Round = hunt.Round + 1, Broke = hunt.Broke + (broke ? 1 : 0) });
    }

    /// <param name="putBack">False leaves the found mod off and brings back the rest.</param>
    public void Stop(IReadOnlyList<Mod> mods, bool putBack)
    {
        if (Hunt is not { } hunt) return;
        Switch(mods, hunt, putBack ? hunt.Original : [.. hunt.Original.Except(hunt.Suspects, StringComparer.OrdinalIgnoreCase)]);
        Save(null);
    }

    private void Step(IReadOnlyList<Mod> mods, CrashHunt next)
    {
        next = next with { Testing = next.Found ? [.. next.Original.Except(next.Suspects, StringComparer.OrdinalIgnoreCase)] : Half(mods, next) };
        var before = Hunt;
        Save(next);
        try { Switch(mods, next, next.Testing); }
        catch { Save(before); throw; }
    }

    private void Switch(IReadOnlyList<Mod> mods, CrashHunt hunt, IReadOnlyList<string> on)
    {
        var (mine, wanted) = (Set(hunt.Original), Set(on));
        toggler.SetMany(mods.Where(m => mine.Contains(m.Folder)).ToDictionary(m => m, m => wanted.Contains(m.Folder)));
    }

    /// <summary>Half of the suspects, with what they need to run.</summary>
    private List<string> Half(IReadOnlyList<Mod> mods, CrashHunt hunt)
    {
        var original = Set(hunt.Original);
        var usable = mods.Where(m => original.Contains(m.Folder)).ToList();
        var byFolder = usable.ToDictionary(m => m.Folder, StringComparer.OrdinalIgnoreCase);
        var half = hunt.Suspects.Count / 2;
        List<string>? best = null;
        foreach (var part in new[] { hunt.Suspects.Take(half), hunt.Suspects.Skip(half) })
        {
            var on = Set(part);
            var open = new Queue<string>(on);
            while (open.TryDequeue(out var folder))
                if (byFolder.TryGetValue(folder, out var mod))
                    foreach (var need in needs(mod, usable)) if (on.Add(need.Folder)) open.Enqueue(need.Folder);
            var tested = hunt.Suspects.Count(on.Contains);
            if (tested == hunt.Suspects.Count) continue;   // would tell nothing
            if (best is null || Uneven(tested) < Uneven(hunt.Suspects.Count(best.Contains))) best = [.. on];
        }
        return best ?? [.. hunt.Suspects.Take(half)];   // they all need each other, so some have to run without

        int Uneven(int tested) => Math.Abs(hunt.Suspects.Count - 2 * tested);
    }

    private static HashSet<string> Set(IEnumerable<string> folders) => new(folders, StringComparer.OrdinalIgnoreCase);
    private void Save(CrashHunt? hunt) { var next = new State(hunt); JsonFile.Save(file, next); state = next; }
}
