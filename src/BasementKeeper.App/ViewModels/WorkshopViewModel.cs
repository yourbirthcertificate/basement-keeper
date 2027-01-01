using System.Collections.ObjectModel;
using System.Globalization;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed partial class WorkshopCard(WorkshopItem item) : ObservableObject
{
    public string Id => item.Id;
    public string Title => item.Title;
    public string Letter => Title.FirstOrDefault(char.IsLetterOrDigit, '?').ToString().ToUpperInvariant();
    public string? Picture => item.PreviewUrl is { Length: > 0 } url ? url + "?imw=360&imh=240&ima=fit&impolicy=Letterbox" : null;
    public string Likes => $"{item.Likes.ToString("N0", CultureInfo.InvariantCulture)} {(item.Likes == 1 ? "like" : "likes")}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText), nameof(ButtonName))]
    public partial bool Subscribed { get; set; } = item.Subscribed;
    public string ButtonText => Subscribed ? "Unsubscribe" : "Subscribe";
    public string ButtonName => Subscribed ? $"Unsubscribe from {Title}" : $"Subscribe to {Title}";
}

public sealed partial class WorkshopViewModel(MainViewModel main) : ObservableObject
{
    private string shownText = "";
    private int page, run;
    private bool opened, choosing;

    public ObservableCollection<WorkshopCard> Cards { get; } = [];
    public IReadOnlyList<WorkshopSort> Sorts { get; } = Enum.GetValues<WorkshopSort>();
    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial WorkshopSort Sort { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial bool HasMore { get; private set; }
    /// <summary>Why there is nothing to see.</summary>
    [ObservableProperty] public partial string? Message { get; private set; }

    partial void OnSortChanged(WorkshopSort value) { if (!choosing) _ = Start(); }

    internal void Opened()
    {
        if (opened) return;
        opened = true;
        SearchCommand.Execute(null);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Search()
    {
        // Words are best ranked by how well they match, and without words nothing can match.
        var (had, has) = (shownText.Length > 0, Query.Trim().Length > 0);
        choosing = true;
        if (has && !had && Sort == WorkshopSort.Popular) Sort = WorkshopSort.Best;
        else if (!has && Sort == WorkshopSort.Best) Sort = WorkshopSort.Popular;
        choosing = false;
        return Start();
    }

    private Task Start()
    {
        opened = true;
        shownText = Query.Trim();
        return Load(1);
    }

    [RelayCommand]
    private Task More() => Load(page + 1);

    private async Task Load(int wanted)
    {
        var mine = ++run;
        (IsBusy, Message) = (true, null);
        try
        {
            var found = await main.Services.Workshop.Search(shownText, Sort, wanted);
            if (mine != run) return;   // a newer search has started
            if (wanted == 1) Cards.Clear();
            var have = Cards.Select(c => c.Id).ToHashSet();   // the ranking can move between two pages
            foreach (var item in found.Items) if (have.Add(item.Id)) Cards.Add(new WorkshopCard(item));
            page = wanted;
            HasMore = found.Items.Count > 0 && page * 50 < found.Total;
            if (Cards.Count == 0) Message = "Nothing on the Workshop matches that.";
        }
        catch (WorkshopException e) when (mine == run)
        {
            if (wanted > 1) { main.Notice = new Notice(e.Message); return; }
            Cards.Clear();
            (HasMore, Message) = (false, e.Message);
        }
        catch (WorkshopException) { }
        finally { if (mine == run) IsBusy = false; }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task Toggle(WorkshopCard card)
    {
        var on = !card.Subscribed;
        if (!await Set(card, on)) return;
        main.Notice = new Notice(on ? $"Subscribed to {card.Title}. Isaac adds it the next time it starts." : $"Unsubscribed from {card.Title}. Isaac removes it the next time it starts.",
            async () => await Set(card, !on));
    }

    private async Task<bool> Set(WorkshopCard card, bool on)
    {
        try { await main.Services.Workshop.SetSubscribed(card.Id, on); }
        catch (WorkshopException e) { main.Notice = new Notice(e.Message); return false; }
        card.Subscribed = on;
        return true;
    }

    [RelayCommand]
    private void OpenItem(WorkshopCard card) => main.Try(() => main.Services.Dialogs.Open($"steam://url/CommunityFilePage/{card.Id}"));
    [RelayCommand]
    private void OpenSteam() => main.Try(() => main.Services.Dialogs.Open($"steam://url/SteamWorkshopPage/{GameLocator.AppId}"));
}
