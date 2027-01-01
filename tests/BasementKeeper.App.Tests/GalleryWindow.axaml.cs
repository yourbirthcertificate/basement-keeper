using Avalonia.Controls;
using BasementKeeper.App.Controls;

namespace BasementKeeper.App.Tests;

// Temporary: shows every control and style until the real pages exist.
public partial class GalleryWindow : Window
{
    public GalleryWindow()
    {
        InitializeComponent();
        Rooms.SelectedKey = "mods";
        Rooms.ItemsSource = new RoomItem[]
        {
            new("mods", "Mods", Icons.Mods, 0),
            new("order", "Load order", Icons.Order, 0),
            new("workshop", "Workshop", Icons.Workshop, 0),
            new("diagnose", "Diagnose", Icons.Diagnose, 2),
            new("changed", "What changed", Icons.Changed, 0),
            new("conflicts", "Conflicts", Icons.Conflicts, 14),
            new("backups", "Backups", Icons.Backups, 0),
            new("repentogon", "REPENTOGON", Icons.Repentogon, 0),
        };
    }
}
