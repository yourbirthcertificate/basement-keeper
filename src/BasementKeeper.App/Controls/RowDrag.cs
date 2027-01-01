using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace BasementKeeper.App.Controls;

/// <summary>Lets the mouse drag rows within and between lists. Shows a line where the row will land.</summary>
/// <param name="label">Follows the mouse. It and the line must be direct children of the surface, a Canvas over the lists.</param>
/// <param name="drop">Gets the row, the list and the row it lands before, or null for the end.</param>
public sealed class RowDrag
{
    private const double StartDistance = 6, ScrollZone = 32, ScrollStep = 14;
    private readonly Control area;
    private readonly IReadOnlyList<ListBox> lists;
    private readonly ContentControl label;
    private readonly Control line;
    private readonly Action<object, ListBox, object?> drop;
    private readonly DispatcherTimer scroll = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private object? row;
    private Point start, at;
    private bool dragging;

    public RowDrag(Control area, IReadOnlyList<ListBox> lists, ContentControl label, Control line, Action<object, ListBox, object?> drop)
    {
        (this.area, this.lists, this.label, this.line, this.drop) = (area, lists, label, line, drop);
        area.AddHandler(InputElement.PointerPressedEvent, Pressed, RoutingStrategies.Tunnel, true);
        area.AddHandler(InputElement.PointerMovedEvent, Moved, RoutingStrategies.Tunnel, true);
        area.AddHandler(InputElement.PointerReleasedEvent, Released, RoutingStrategies.Tunnel, true);
        area.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => { if (dragging) Stop(); }, RoutingStrategies.Direct | RoutingStrategies.Bubble, true);
        area.AddHandler(InputElement.KeyDownEvent, (_, e) => { if (dragging && e.Key == Key.Escape) { Stop(); e.Handled = true; } }, RoutingStrategies.Tunnel);
        area.DetachedFromVisualTree += (_, _) => Stop();
        scroll.Tick += (_, _) => ScrollNearEdge();
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        row = null;
        if (e.Pointer.Type != PointerType.Mouse || !e.GetCurrentPoint(area).Properties.IsLeftButtonPressed || e.Source is not Visual source) return;
        if (source.FindAncestorOfType<HeartSwitch>(true) is not null || source.FindAncestorOfType<ScrollBar>(true) is not null) return;
        if (source.FindAncestorOfType<ListBoxItem>(true) is not { } item || !lists.Any(l => l.IsVisualAncestorOf(item))) return;
        (row, start) = (item.DataContext, e.GetPosition(area));
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (row is null) return;
        at = e.GetPosition(area);
        if (!dragging)
        {
            if (Math.Abs(at.X - start.X) < StartDistance && Math.Abs(at.Y - start.Y) < StartDistance) return;
            e.Pointer.Capture(area);
            dragging = true;
            label.Content = row;
            label.IsVisible = true;
            scroll.Start();
        }
        Show();
    }

    private void Show()
    {
        Canvas.SetLeft(label, at.X + 12);
        Canvas.SetTop(label, at.Y + 8);
        line.IsVisible = false;
        if (Target() is not { } target) return;
        var top = target.List.TranslatePoint(default, area)!.Value;
        Canvas.SetLeft(line, top.X);
        Canvas.SetTop(line, Math.Clamp(target.Y, top.Y, top.Y + target.List.Bounds.Height) - 2);
        line.Width = target.List.Bounds.Width;
        line.IsVisible = true;
    }

    private (ListBox List, object? Before, double Y)? Target()
    {
        foreach (var list in lists)
        {
            if (list.TranslatePoint(default, area) is not { } corner || !new Rect(corner, list.Bounds.Size).Contains(at)) continue;
            var items = list.GetRealizedContainers().Select(c => (Item: c, Top: c.TranslatePoint(default, area)?.Y ?? 0)).OrderBy(c => c.Top).ToList();
            foreach (var (item, y) in items)
                if (at.Y < y + item.Bounds.Height / 2) return (list, item.DataContext, y);
            return (list, null, items.Count > 0 ? items[^1].Top + items[^1].Item.Bounds.Height : corner.Y);
        }
        return null;
    }

    private void ScrollNearEdge()
    {
        foreach (var list in lists)
        {
            if (list.TranslatePoint(default, area) is not { } corner || !new Rect(corner, list.Bounds.Size).Contains(at) || list.Scroll is not { } view) continue;
            var step = at.Y < corner.Y + ScrollZone ? -ScrollStep : at.Y > corner.Y + list.Bounds.Height - ScrollZone ? ScrollStep : 0;
            if (step == 0) return;
            view.Offset = new Vector(view.Offset.X, Math.Clamp(view.Offset.Y + step, 0, Math.Max(0, view.Extent.Height - view.Viewport.Height)));
            Show();
        }
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        var (moved, target) = (row, dragging ? Target() : null);
        var was = dragging;
        Stop();
        if (!was) return;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (moved is not null && target is { } t) drop(moved, t.List, t.Before);
    }

    private void Stop()
    {
        (row, dragging) = (null, false);
        scroll.Stop();
        label.IsVisible = line.IsVisible = false;
    }
}
