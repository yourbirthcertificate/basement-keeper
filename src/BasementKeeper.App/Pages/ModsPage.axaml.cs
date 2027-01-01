using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App.Pages;

public partial class ModsPage : UserControl
{
    public ModsPage()
    {
        InitializeComponent();
        // Before the list sees it, because the list uses Space itself.
        ModList.AddHandler(KeyDownEvent, ListKeyDown, RoutingStrategies.Tunnel);
    }

    private void ListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || ModList.SelectedItem is not ModRow row) return;
        row.Enabled = !row.Enabled;
        e.Handled = true;
    }

    private void ProfilePicked(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not ModsViewModel model || ProfileBox.SelectedItem as string == model.SelectedProfile) return;
        if (ProfileBox.SelectedItem is string name) model.SelectedProfile = name;
        // Shows the old name again if the switch was refused.
        Dispatcher.UIThread.Post(() => ProfileBox.SelectedItem = model.SelectedProfile);
    }

    private void SaveProfile(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ModsViewModel model) return;
        model.SaveAsNewCommand.Execute(null);
        if (model.NewProfileName.Length == 0 && model.HasProfile) SaveAsNew.Flyout?.Hide();
    }
}
