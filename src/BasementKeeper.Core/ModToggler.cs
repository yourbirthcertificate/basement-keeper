namespace BasementKeeper.Core;

public sealed class ModToggler(WriteGuard guard)
{
    public void Set(Mod mod, bool enabled) => SetMany(new Dictionary<Mod, bool> { [mod] = enabled });

    /// <summary>Changes all of them, or puts back what was already changed and throws.</summary>
    public void SetMany(IReadOnlyDictionary<Mod, bool> changes)
    {
        var undo = new Stack<Action>();
        try
        {
            foreach (var (mod, enabled) in changes)
            {
                var file = Path.Combine(mod.FullPath, ModScanner.DisableFile);
                if (File.Exists(file) != enabled) continue;   // already as asked
                guard.ThrowIfRunning();
                if (enabled)
                {
                    var content = File.ReadAllBytes(file);
                    File.Delete(file);
                    undo.Push(() => File.WriteAllBytes(file, content));
                }
                else
                {
                    File.WriteAllBytes(file, []);
                    undo.Push(() => File.Delete(file));
                }
            }
        }
        catch
        {
            foreach (var step in undo) step();
            throw;
        }
    }
}
