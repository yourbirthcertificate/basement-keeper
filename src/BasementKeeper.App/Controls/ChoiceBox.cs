using Avalonia.Controls;
using Avalonia.Input;

namespace BasementKeeper.App.Controls;

/// <summary>A dropdown that only changes when something is picked from its open list, never by scrolling or typing over it.</summary>
public class ChoiceBox : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (IsDropDownOpen) base.OnPointerWheelChanged(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (IsDropDownOpen) base.OnTextInput(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!IsDropDownOpen && e.Key is (Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown))
        {
            if (e.Key is Key.Up or Key.Down) IsDropDownOpen = true;
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }
}
