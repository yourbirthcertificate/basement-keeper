using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BasementKeeper.App.Controls;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App.Pages;

public partial class ModsPage : UserControl
{
    private ModRow? lastHeart;

    public ModsPage()
    {
        InitializeComponent();
        _ = new RowDrag(this, [OnList, OffList], DragLabel, DropLine, (row, list, before) => Model?.Drop((ModRow)row, list == OnList, before as ModRow));
        // Before the lists see them, because they use Space and the arrows themselves.
        foreach (var list in new[] { OnList, OffList }) list.AddHandler(KeyDownEvent, ListKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, HeartPressed, RoutingStrategies.Tunnel);
        ReviewPanel.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && ReviewPanel.IsVisible) Dispatcher.UIThread.Post(() => SaveOrderButton.Focus()); };
    }

    private ModsViewModel? Model => DataContext as ModsViewModel;

    /// <summary>A switched mod leaves its list, so the second click of a double click would hit the next one.</summary>
    private void HeartPressed(object? sender, PointerPressedEventArgs e)
    {
        if ((e.Source as Avalonia.Visual)?.FindAncestorOfType<HeartSwitch>(true)?.DataContext is not ModRow row) { lastHeart = null; return; }
        if (e.ClickCount > 1 && lastHeart is not null && row != lastHeart) { e.Handled = true; return; }
        lastHeart = row;
    }

    private void Picked(object? sender, SelectionChangedEventArgs e)
    {
        // The other list clears itself when one is chosen here. Only a choice counts.
        if (Model is { } model && (sender as ListBox)?.SelectedItem is ModRow row) model.Selected = row;
    }

    private void ListKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not ListBox list || list.SelectedItem is not ModRow row || Model is not { } model) return;
        if (e.Key == Key.Space)
        {
            var at = list.SelectedIndex;
            var was = row.Enabled;
            row.Enabled = !was;
            if (row.Enabled != was) KeepFocus(list, at);
            e.Handled = true;
        }
        else if (e.KeyModifiers == KeyModifiers.Alt && e.Key is (Key.Up or Key.Down) && list == OnList)
        {
            (e.Key == Key.Up ? model.EarlierCommand : model.LaterCommand).Execute(row);
            KeepFocus(list, list.Items.IndexOf(row));
            e.Handled = true;
        }
    }

    /// <summary>Goes on with the mod that is now in this place, so the keyboard never loses its spot.</summary>
    private void KeepFocus(ListBox list, int index)
    {
        if (list.ItemCount == 0 || Model is not { } model) return;
        index = Math.Clamp(index, 0, list.ItemCount - 1);
        model.Selected = list.Items[index] as ModRow;
        list.ScrollIntoView(index);
        Dispatcher.UIThread.Post(() => list.ContainerFromIndex(index)?.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
    }

    private void ReviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Model?.CloseReviewCommand.Execute(null);
        e.Handled = true;
    }

    private void ProfilePicked(object? sender, SelectionChangedEventArgs e)
    {
        if (Model is not { } model || ProfileBox.SelectedItem as string == model.SelectedProfile) return;
        if (ProfileBox.SelectedItem is string name) model.SelectedProfile = name;
        // Shows the old name again if the switch was refused.
        Dispatcher.UIThread.Post(() => ProfileBox.SelectedItem = model.SelectedProfile);
    }

    private void SaveProfile(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model) return;
        model.SaveAsNewCommand.Execute(null);
        if (model.NewProfileName.Length == 0 && model.HasProfile) SaveAsNew.Flyout?.Hide();
    }
}
