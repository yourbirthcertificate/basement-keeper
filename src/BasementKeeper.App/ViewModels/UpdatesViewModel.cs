using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

/// <summary>Offers new versions. Nothing is downloaded before the user says so.</summary>
public sealed partial class UpdatesViewModel(MainViewModel main) : ObservableObject
{
    public bool CanUpdate => main.Services.Updates.CanUpdate;
    public bool Automatic => main.Settings.CheckForUpdates;
    [ObservableProperty] public partial string? NewVersion { get; private set; }
    [ObservableProperty] public partial string? Text { get; private set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }

    /// <summary>Stays quiet if it fails, because nobody asked.</summary>
    public async Task CheckAtStart()
    {
        if (!CanUpdate || !Automatic) return;
        try { NewVersion = await main.Services.Updates.Check(); } catch (IOException) { }
    }

    [RelayCommand]
    private Task Check() => Work("Looking for a new version", async () =>
    {
        NewVersion = await main.Services.Updates.Check();
        Text = NewVersion is null ? "You have the newest version." : null;
    });

    [RelayCommand]
    private async Task Install()
    {
        if (main.Launch.IsBusy) { Text = "Isaac is starting. Update when it's done."; return; }
        await Work("Downloading", async () =>
        {
            await main.Services.Updates.Download(percent => main.Services.InBackground(() => { }, () => Text = $"Downloading, {percent}%"));
            if (main.Launch.IsBusy) { Text = "Isaac is starting. Update when it's done."; return; }
            main.Services.Workshop.Close();   // its helper runs from the same folder
            Text = "Restarting";
            main.Services.Updates.Restart();
        });
    }

    [RelayCommand]
    private void FlipAutomatic()
    {
        main.Remember(s => s with { CheckForUpdates = !s.CheckForUpdates });
        OnPropertyChanged(nameof(Automatic));
    }

    [RelayCommand]
    private void OpenPage() => main.Try(() => main.Services.Dialogs.Open(BasementKeeper.App.Updates.Page + "/releases/latest"));
    [RelayCommand]
    private void Show() => main.CurrentPage = "settings";

    private async Task Work(string text, Func<Task> work)
    {
        if (IsBusy) return;
        (IsBusy, Text) = (true, text);
        try { await work(); }
        catch (IOException e) { Text = e.Message; }
        finally { IsBusy = false; }
    }
}
