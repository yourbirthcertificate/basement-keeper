namespace BasementKeeper.Core;

public static class SafeFile
{
    /// <summary>Writes beside the target, checks the result, then replaces the target in one step.</summary>
    public static void WriteAllText(string path, string text) => WriteAllBytes(path, System.Text.Encoding.UTF8.GetBytes(text));

    public static void WriteAllBytes(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes)) throw new IOException($"{Path.GetFileName(path)} was not written correctly.");
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
