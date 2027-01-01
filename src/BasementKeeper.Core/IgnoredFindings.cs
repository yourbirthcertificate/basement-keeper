namespace BasementKeeper.Core;

/// <summary>Problems the user chose to ignore. They come back when a newer log has them too.</summary>
public sealed class IgnoredFindings(string dataDir)
{
    private sealed record State(DateTimeOffset? Run, List<string> Keys);
    private readonly string file = Path.Combine(dataDir, "ignored.json");
    private State? state;
    private State Current => state ??= JsonFile.Load(file, new State(null, []));

    public bool IsIgnored(DateTimeOffset? run, Finding finding) =>
        Current.Run == run && Current.Keys.Contains(finding.Key, StringComparer.OrdinalIgnoreCase);

    public void Ignore(DateTimeOffset? run, Finding finding) =>
        Save(new State(run, [.. Current.Run == run ? Current.Keys : [], finding.Key]));

    public void Restore(Finding finding) =>
        Save(Current with { Keys = [.. Current.Keys.Where(k => !k.Equals(finding.Key, StringComparison.OrdinalIgnoreCase))] });

    public void Forget() => Save(new State(null, []));

    private void Save(State next) { JsonFile.Save(file, next); state = next; }
}
