using Avalonia.Media;

namespace BasementKeeper.App.Controls;

/// <summary>Line icons on a 24 by 24 grid. Draw them with a round 2.4 wide stroke and no fill.</summary>
public static class Icons
{
    public static Geometry Mods { get; } = Geometry.Parse("M4.2 5.3 19.8 4.6 20.3 19.1 3.8 19.4ZM4 10.4C9 9.7 15 10.5 20 9.9M9.3 5.2C8.8 10 9.5 15 9.1 19.1");
    public static Geometry Order { get; } = Geometry.Parse("M4.8 6.2 14 5.7M5 12.3 15.6 11.8M5.2 18.1 11.2 18.4M19.2 5C18.8 9.5 19.5 14 19.1 18.3M16.1 15.2 19.1 19.2 22 14.9");
    public static Geometry Workshop { get; } = Geometry.Parse("M3.9 10.2 6.2 4.3 18 3.9 20.2 9.8ZM5.2 10.4 4.8 20.1 19.2 19.8 18.9 10M9.2 19.8 9 14.2 15.1 13.9 14.9 19.7");
    public static Geometry Diagnose { get; } = Geometry.Parse("M12.1 3.1C6.8 2.9 3.8 6.2 4.1 10.2 4.2 13 5 14.2 7.1 15.1L6.9 19.9 17.1 20.2 16.9 14.9C19 14 20.1 12.8 19.9 10 19.9 5.9 17 3.2 12.1 3.1ZM8.2 9.7 8 12.1M15.9 9.9 16.1 12M10.1 19.8 9.9 17.2M14 20 14.1 17");
    public static Geometry Changed { get; } = Geometry.Parse("M12.2 4.1C17.5 4 20.3 8 20 12.3 19.6 17 16 20.2 11.8 20 7.4 19.8 4 16.4 4.1 11.9M5.2 3.3 4.9 8.2 10.1 7.9M12 8.1 11.9 13 15.2 14.9");
    public static Geometry Conflicts { get; } = Geometry.Parse("M4 4.3 17.1 16.9M20.1 3.9 6.8 17.2M3.1 14.8 9.2 21M20.9 15.1 15 20.9");
    public static Geometry Backups { get; } = Geometry.Parse("M4.1 9.2C3.8 3.1 20.1 2.9 20 9L20.2 19.8 3.9 20.1ZM4 12.2C9 11.6 15 12.4 20 11.9M10.1 12.1 9.9 16.2 14.1 16 14 12");
    public static Geometry Repentogon { get; } = Geometry.Parse("M12.1 2.9C11.8 9 12.4 15 12 21M6 8.2 18.1 7.8M8.1 21.1 16 20.8");
    /// <summary>Three sliders.</summary>
    public static Geometry Settings { get; } = Geometry.Parse("M4 6.9 20.1 6.5M3.9 12.3 20 12M4.2 17.6 19.8 17.4M8.2 4.4 8 9.1M15.9 9.8 16.1 14.3M10.2 15.2 10 19.8");
}
