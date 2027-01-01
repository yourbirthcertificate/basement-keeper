using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

/// <summary>A made-up Steam library, game and documents folder in a temp directory.</summary>
public sealed class FakeGame : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("bk-test-").FullName;
    public GamePaths Paths { get; }

    public FakeGame()
    {
        var steam = Path.Combine(Root, "Steam");
        var game = Path.Combine(steam, "steamapps", "common", "The Binding of Isaac Rebirth");
        Paths = new GamePaths(game, Path.Combine(game, "mods"),
            Path.Combine(Root, "Documents", "My Games", "Binding of Isaac Repentance+"), steam);
        Directory.CreateDirectory(Paths.ModsDir);
        Directory.CreateDirectory(Paths.DocsDir);
        File.WriteAllText(Path.Combine(game, "isaac-ng.exe"), "");
    }

    public string AddMod(string folder, string? name = null, string? id = null, bool enabled = true, bool lua = true, string? rawXml = null)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Paths.ModsDir, folder)).FullName;
        File.WriteAllText(Path.Combine(dir, "metadata.xml"), rawXml ?? $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <metadata>
                <name>{System.Security.SecurityElement.Escape(name ?? folder)}</name>
                <directory>{folder}</directory>
                <id>{id}</id>
                <description>Test mod</description>
                <version>1.2</version>
                <tag id="Lua"/>
                <tag id="Items"/>
            </metadata>
            """);
        if (lua) File.WriteAllText(Path.Combine(dir, "main.lua"), "");
        if (!enabled) File.WriteAllText(Path.Combine(dir, "disable.it"), "");
        return dir;
    }

    public IReadOnlyList<Mod> Scan() => ModScanner.Scan(Paths.ModsDir);
    public Mod Mod(string folder) => Scan().Single(m => m.Folder == folder);

    public void Dispose() => Directory.Delete(Root, true);
}
