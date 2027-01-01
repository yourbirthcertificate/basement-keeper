using Avalonia.Controls;

namespace BasementKeeper.App.Pages;

public partial class WorkshopPage : UserControl
{
    public WorkshopPage() => InitializeComponent();

    /// <summary>As many columns as fit.</summary>
    private void GridResized(object? sender, SizeChangedEventArgs e)
    {
        if (sender is ItemsControl { ItemsPanelRoot: Avalonia.Controls.Primitives.UniformGrid grid }) grid.Columns = Math.Max(2, (int)(e.NewSize.Width / 235));
    }
}
