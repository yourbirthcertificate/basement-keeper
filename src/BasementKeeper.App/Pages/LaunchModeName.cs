using System.Globalization;
using Avalonia.Data.Converters;
using BasementKeeper.Core;

namespace BasementKeeper.App.Pages;

public sealed class LaunchModeName : IValueConverter
{
    public static LaunchModeName Instance { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is LaunchMode.Vanilla ? "Vanilla" : "REPENTOGON";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
