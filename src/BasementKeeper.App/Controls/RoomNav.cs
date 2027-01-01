using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace BasementKeeper.App.Controls;

public record RoomItem(string Key, string Label, Geometry Icon, int Count)
{
    public bool HasCount => Count > 0;

    public string AccessibleName => Count switch
    {
        <= 0 => Label,
        1 => $"{Label}, 1 problem",
        _ => $"{Label}, {Count} problems",
    };
}

/// <summary>The pages of the app as connected rooms. Set ItemsSource to RoomItems and bind SelectedKey.</summary>
public class RoomNav : ListBox
{
    public static readonly StyledProperty<string?> SelectedKeyProperty =
        AvaloniaProperty.Register<RoomNav, string?>(nameof(SelectedKey), defaultBindingMode: BindingMode.TwoWay);

    public RoomNav()
    {
        SelectionChanged += (_, _) => OnRoomPicked();
        ItemsView.CollectionChanged += OnRoomsChanged;
    }

    public string? SelectedKey { get => GetValue(SelectedKeyProperty); set => SetValue(SelectedKeyProperty, value); }

    protected override Type StyleKeyOverride => typeof(RoomNav);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedKeyProperty || change.Property == ItemsSourceProperty)
            SelectRoom();
    }

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        base.PrepareContainerForItemOverride(container, item, index);
        if (item is RoomItem room)
            AutomationProperties.SetName(container, room.AccessibleName);
    }

    private void OnRoomsChanged(object? sender, NotifyCollectionChangedEventArgs e) => SelectRoom();

    private void SelectRoom()
    {
        var room = ItemsView.OfType<RoomItem>().FirstOrDefault(r => r.Key == SelectedKey);
        if (!Equals(SelectedItem, room))
            SelectedItem = room;
    }

    private void OnRoomPicked()
    {
        if (SelectedItem is RoomItem room)
            SetCurrentValue(SelectedKeyProperty, room.Key);
        else
            SelectRoom();   // Ctrl+click or a refreshed list cleared it. One room is always open.
    }
}
