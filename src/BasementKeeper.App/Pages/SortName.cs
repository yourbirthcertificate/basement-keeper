using System.Globalization;
using Avalonia.Data.Converters;
using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;

namespace BasementKeeper.App.Pages;

public sealed class SortName : IValueConverter
{
    public static SortName Instance { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        OnSort.LoadOrder => "Load order",
        OnSort.WarningsFirst => "Warnings first",
        OffSort.Newest => "Newest first",
        WorkshopSort.Popular => "Most popular",
        WorkshopSort.Best => "Best match",
        WorkshopSort.Trending => "Popular this month",
        WorkshopSort.Newest => "Newest",
        _ => "Name",
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
