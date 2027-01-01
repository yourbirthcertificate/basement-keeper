using Avalonia.Controls;
using Avalonia.Threading;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App.Pages;

public partial class RepentogonPage : UserControl
{
    public RepentogonPage() => InitializeComponent();

    /// <summary>Also fires when the list is refreshed, and only a choice from the open list counts.</summary>
    private void LuaMemoryPicked(object? sender, SelectionChangedEventArgs e)
    {
        if (!LuaMemoryBox.IsDropDownOpen || LuaMemoryBox.SelectedItem is not MemoryChoice choice || DataContext is not RepentogonViewModel model) return;
        Dispatcher.UIThread.Post(() =>
        {
            model.PickLuaMemoryCommand.Execute(choice);
            LuaMemoryBox.SetCurrentValue(ComboBox.SelectedItemProperty, model.LuaMemory);   // shows the old one again if it was refused
        });
    }
}
