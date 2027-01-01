using System.Text.Json;
using System.Text.Json.Serialization;

namespace BasementKeeper.Core;

internal static class JsonFile
{
    internal static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>Returns the fallback if the file is missing. A damaged file is renamed, never overwritten.</summary>
    public static T Load<T>(string path, T fallback) where T : class
    {
        if (!File.Exists(path)) return fallback;
        try
        {
            if (JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) is { } value) return value;
        }
        catch (JsonException) { }
        File.Move(path, $"{path}.{DateTime.UtcNow:yyyyMMddHHmmssfff}.damaged");
        return fallback;
    }

    public static void Save<T>(string path, T value) => SafeFile.WriteAllText(path, JsonSerializer.Serialize(value, Options));
}
