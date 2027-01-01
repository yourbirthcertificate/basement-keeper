namespace BasementKeeper.Core;

public static class SafeFile
{
    /// <summary>Writes beside the target, checks the result, then replaces the target in one step.</summary>
    public static void WriteAllText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, text);
            if (File.ReadAllText(temp) != text) throw new IOException($"{Path.GetFileName(path)} was not written correctly.");
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
