using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BasementKeeper.Core;

/// <summary>Changes the name in a metadata.xml and leaves every other byte as it was.</summary>
public static partial class MetadataName
{
    [GeneratedRegex(@"<!--.*?-->|<!\[CDATA\[.*?\]\]>|(?<open><name(?:\s[^>]*)?(?<!/)>)(?<value>.*?)</name\s*>", RegexOptions.Singleline)]
    private static partial Regex NameElement();

    public static byte[] Replace(byte[] file, string newName)
    {
        // Latin-1 maps each byte to one character, so positions in the text are positions in the file.
        var text = Encoding.Latin1.GetString(file);
        var name = NameElement().Matches(text).FirstOrDefault(m => m.Groups["open"].Success)
            ?? throw new InvalidDataException("This mod's metadata.xml has no name to change.");
        var value = name.Groups["value"];
        byte[] result = [.. file[..value.Index], .. Encoding.UTF8.GetBytes(SecurityElement.Escape(newName)), .. file[(value.Index + value.Length)..]];

        var (before, after) = (Load(file), Load(result));
        if (after.Root?.Element("name")?.Value != newName) throw new InvalidDataException("This mod's name can't be changed safely.");
        before.Root!.Element("name")!.Value = newName;
        if (!XNode.DeepEquals(before, after)) throw new InvalidDataException("This mod's name can't be changed safely.");
        return result;
    }

    private static XDocument Load(byte[] bytes)
    {
        try { using var stream = new MemoryStream(bytes); return XDocument.Load(stream, LoadOptions.PreserveWhitespace); }
        catch (System.Xml.XmlException) { throw new InvalidDataException("This mod's metadata.xml can't be read."); }
    }
}
