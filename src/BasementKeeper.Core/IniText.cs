using System.Text;

namespace BasementKeeper.Core;

/// <summary>Changes single values in an .ini file. Every other byte stays as it was.</summary>
internal static class IniText
{
    // One byte is one character, so text in any encoding survives.
    private static readonly Encoding Bytes = Encoding.Latin1;

    public static string? Get(string path, string section, string key)
    {
        var lines = Lines(Bytes.GetString(File.ReadAllBytes(path)));
        return Find(lines, section, key).At is >= 0 and var at ? lines[at][(lines[at].IndexOf('=') + 1)..].Trim() : null;
    }

    public static void Set(string path, string section, string key, string value)
    {
        var text = Bytes.GetString(File.ReadAllBytes(path));
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = Lines(text);
        var (at, end) = Find(lines, section, key);
        if (at >= 0)
        {
            var (line, equals) = (lines[at], lines[at].IndexOf('='));
            var old = line[(equals + 1)..];
            var start = equals + 1 + (old.Length - old.TrimStart(' ', '\t').Length);
            lines[at] = line[..start] + value + line[(equals + 1 + old.TrimEnd().Length)..];
        }
        else if (end >= 0) lines.Insert(end, $"{key} = {value}{newline}");
        else
        {
            if (lines.Count > 0 && !lines[^1].EndsWith('\n')) lines[^1] += newline;
            lines.Add($"[{section}]{newline}{key} = {value}{newline}");
        }
        SafeFile.WriteAllBytes(path, Bytes.GetBytes(string.Concat(lines)));
    }

    /// <summary>The lines with their line breaks.</summary>
    private static List<string> Lines(string text)
    {
        var lines = new List<string>();
        for (var from = 0; from < text.Length;)
        {
            var next = text.IndexOf('\n', from) is >= 0 and var at ? at + 1 : text.Length;
            lines.Add(text[from..next]);
            from = next;
        }
        return lines;
    }

    /// <summary>The key's line, and where a new key of the section would go. -1 if there is none.</summary>
    private static (int At, int End) Find(List<string> lines, string section, string key)
    {
        var (inside, end) = (false, -1);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (inside) break;
                inside = line[1..^1].Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
                if (inside) end = i + 1;
            }
            else if (inside && line.Length > 0)
            {
                if (!line.StartsWith(';') && !line.StartsWith('#') && line.Split('=', 2) is [var name, _] && name.Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return (i, end);
                if (lines[i].EndsWith('\n')) end = i + 1;
            }
        }
        return (-1, end);
    }
}
