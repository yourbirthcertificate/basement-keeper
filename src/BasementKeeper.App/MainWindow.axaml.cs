using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BasementKeeper.App.Controls;
using BasementKeeper.App.ViewModels;

namespace BasementKeeper.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer gameCheck = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer noticeTime = new() { Interval = TimeSpan.FromSeconds(8) };
    private MainViewModel? model;

    public MainWindow()
    {
        InitializeComponent();
        gameCheck.Tick += (_, _) => model?.CheckGame();
        noticeTime.Tick += (_, _) => { noticeTime.Stop(); if (model is not null) model.Notice = null; };
        Opened += (_, _) => { gameCheck.Start(); _ = model?.Updates.CheckAtStart(); };
        Closed += (_, _) => { gameCheck.Stop(); noticeTime.Stop(); };
        Activated += (_, _) => model?.Refresh();   // Steam may have added or updated mods meanwhile
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (model is not null) model.PropertyChanged -= ModelChanged;
        model = DataContext as MainViewModel;
        if (model is null) return;
        model.PropertyChanged += ModelChanged;
        ShowRooms();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ProblemCount)) ShowRooms();
        // After the layout, because a hidden button can't take focus.
        if (e.PropertyName == nameof(MainViewModel.RunWarning))
            Dispatcher.UIThread.Post(() => (model?.RunWarning is not { } warning ? PlayButton : warning.CanPutBack ? PutModsBackButton : CancelPlayButton).Focus(), DispatcherPriority.Loaded);
        if (e.PropertyName == nameof(MainViewModel.Notice)) { noticeTime.Stop(); if (model!.Notice is not null) noticeTime.Start(); }
    }

    private void Minimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize(object? sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();

    private void ShowRooms()
    {
        Nav.ItemsSource = new RoomItem[]
        {
            new("mods", "Mods", Icons.Mods, 0),
            new("workshop", "Workshop", Icons.Workshop, 0),
            new("diagnose", "Diagnose", Icons.Diagnose, model!.ProblemCount),
            new("backups", "Backups", Icons.Backups, 0),
            new("repentogon", "REPENTOGON", Icons.Repentogon, 0),
            new("settings", "Settings", Icons.Settings, 0),
        };
    }
}
