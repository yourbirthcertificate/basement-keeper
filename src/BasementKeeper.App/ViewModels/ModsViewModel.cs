using System.Collections.ObjectModel;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public enum OnSort { LoadOrder, Name, WarningsFirst }
public enum OffSort { Name, Newest }

public sealed record RenameRow(string From, string To);

public sealed partial class ModsViewModel : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Issue>> NoIssues = new Dictionary<string, IReadOnlyList<Issue>>();
    private readonly MainViewModel main;
    private readonly Dictionary<string, ModRow> rows = new(StringComparer.OrdinalIgnoreCase);
    private readonly ProfileStore store;
    private readonly SteamRequirements steam;
    private readonly ModChecks checks;
    private readonly OverlapFinder finder = new();
    private IReadOnlyList<Profile> profiles = [];
    private IReadOnlyList<Mod> order = [];            // all installed mods, as they should load
    private IReadOnlyList<string>? edited;            // the same, while it has changes that aren't saved
    private IReadOnlyList<Overlap> overlaps = [];
    private IReadOnlyDictionary<string, IReadOnlyList<Issue>> issues = NoIssues;
    private IReadOnlyDictionary<string, string> reasons = new Dictionary<string, string>();
    private bool updating, toldAboutDamage;
    private int overlapRun;

    public ModsViewModel(MainViewModel main)
    {
        this.main = main;
        store = new ProfileStore(main.Services.DataDir, main.Toggler);
        steam = new SteamRequirements(main.Services.DataDir, main.Services.Http, main.Services.Clock, main.Services.SteamPause);
        checks = new ModChecks(CommunityRules.BuiltIn, steam.Of);
    }

    // The two lists. Always the same collections, so each keeps its scroll position.

    public ObservableCollection<ModRow> On { get; } = [];
    public ObservableCollection<ModRow> Off { get; } = [];
    public string OnTitle => $"On ({main.Mods.Count(m => m.Enabled)})";
    public string OffTitle => $"Off ({main.Mods.Count(m => !m.Enabled)})";
    public bool NoMods => main.Mods.Count == 0;
    public bool NothingMatches => main.Mods.Count > 0 && On.Count + Off.Count == 0;
    public bool HasProblems => main.ProblemCount > 0;
    public string ProblemText => main.ProblemCount == 1 ? "1 mod broke in your last run." : $"{main.ProblemCount} mods broke in your last run.";
    public int WarningCount => rows.Values.Count(r => r.HasWarning);
    public string WarningsTitle => $"Warnings ({WarningCount})";

    public IReadOnlyList<OnSort> OnSorts { get; } = Enum.GetValues<OnSort>();
    public IReadOnlyList<OffSort> OffSorts { get; } = Enum.GetValues<OffSort>();

    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial bool OnlyWarnings { get; set; }
    [ObservableProperty] public partial OnSort SortOn { get; set; }
    [ObservableProperty] public partial OffSort SortOff { get; set; }
    [ObservableProperty] public partial string NewProfileName { get; set; } = "";

    partial void OnQueryChanged(string value) => ShowMatching();
    partial void OnOnlyWarningsChanged(bool value) => ShowMatching();
    partial void OnSortOnChanged(OnSort value) => ShowMatching();
    partial void OnSortOffChanged(OffSort value) => ShowMatching();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedOn), nameof(SelectedOff))]
    public partial ModRow? Selected { get; set; }

    /// <summary>The chosen mod, if it is in this list.</summary>
    public ModRow? SelectedOn => Selected is { Enabled: true } row && On.Contains(row) ? row : null;
    public ModRow? SelectedOff => Selected is { Enabled: false } row && Off.Contains(row) ? row : null;

    [RelayCommand]
    private void ClearSearch() { Query = ""; OnlyWarnings = false; }

    [RelayCommand]
    private void OpenInSteam(ModRow row) { if (row.WorkshopLink is { } link) main.Try(() => main.Services.Dialogs.Open(link)); }

    [RelayCommand]
    private void Fix(RequirementRow row)
    {
        var need = row.Requirement;
        if (need is { State: RequirementState.Missing }) main.Try(() => main.Services.Dialogs.Open($"steam://url/CommunityFilePage/{need.Id}"));
        else if (need.Mod is { } mod) main.SetEnabled(mod, true);
        else main.LaunchMode = LaunchMode.Repentogon;
    }

    internal void Update()
    {
        order = edited is null ? main.Order.Chosen(main.Mods) : LoadOrder.Arrange(main.Mods, edited);
        profiles = store.All();
        if (store.DamagedCopy is { } copy && !toldAboutDamage)
        {
            toldAboutDamage = true;
            main.Notice = new Notice($"Your profiles file was damaged, so its profiles are gone from the list. It was kept as {Path.GetFileName(copy)}.");
        }
        var names = profiles.Select(p => p.Name).ToList();
        if (!names.SequenceEqual(Profiles)) Profiles = names;
        ShowChecks();
        updating = true;
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(SelectedProfile));
        updating = false;
        FindOverlaps();
    }

    private void FindOverlaps()
    {
        var run = ++overlapRun;
        var on = main.Mods.Where(m => m.Enabled).ToList();
        IReadOnlyList<Overlap> found = [];
        main.Services.InBackground(() => found = finder.Find(on), () =>
        {
            if (run != overlapRun) return;   // the mods have changed since
            overlaps = found;
            ShowChecks();
        });
    }

    private void ShowChecks()
    {
        issues = checks.Find(order, overlaps, main.LaunchMode);
        var problems = main.Problems.Where(f => f.Mod is not null).ToDictionary(f => f.Mod!.Folder, StringComparer.OrdinalIgnoreCase);
        foreach (var gone in rows.Keys.Except(order.Select(m => m.Folder), StringComparer.OrdinalIgnoreCase).ToList()) rows.Remove(gone);
        foreach (var mod in order) if (!rows.ContainsKey(mod.Folder)) rows[mod.Folder] = new ModRow(main, mod);
        var place = 0;
        foreach (var mod in order) rows[mod.Folder].Update(mod, problems.GetValueOrDefault(mod.Folder), issues.GetValueOrDefault(mod.Folder, []), mod.Enabled ? ++place : 0);
        ShowMatching();
        foreach (var name in new[] { nameof(OnTitle), nameof(OffTitle), nameof(NoMods), nameof(HasProblems), nameof(ProblemText), nameof(WarningCount), nameof(WarningsTitle), nameof(OrderChanged), nameof(SteamText) })
            OnPropertyChanged(name);
        ProfileMayHaveChanged();
    }

    private void ShowMatching()
    {
        var words = Query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wanted = order.Select(m => rows[m.Folder]).Where(r => (!OnlyWarnings || r.HasWarning) && words.All(r.Contains)).ToList();
        var byName = StringComparer.CurrentCultureIgnoreCase;
        var on = wanted.Where(r => r.Enabled);
        var off = wanted.Where(r => !r.Enabled);
        Fill(On, SortOn switch
        {
            OnSort.Name => on.OrderBy(r => r.Name, byName),
            OnSort.WarningsFirst => on.OrderByDescending(r => r.IsBad).ThenByDescending(r => r.HasWarning),
            _ => on,
        });
        Fill(Off, SortOff == OffSort.Newest ? off.OrderByDescending(r => Changed(r.Mod)) : off.OrderBy(r => r.Name, byName));
        if (Selected is null || !rows.ContainsValue(Selected)) Selected = On.FirstOrDefault(r => r.IsBroken) ?? On.FirstOrDefault() ?? Off.FirstOrDefault();
        OnPropertyChanged(nameof(NothingMatches));
        OnPropertyChanged(nameof(SelectedOn));
        OnPropertyChanged(nameof(SelectedOff));
    }

    private static DateTime Changed(Mod mod) => Directory.GetCreationTimeUtc(mod.FullPath);

    private static void Fill(ObservableCollection<ModRow> list, IEnumerable<ModRow> rows)
    {
        var wanted = rows.ToList();
        var keep = wanted.ToHashSet();
        for (var i = list.Count - 1; i >= 0; i--) if (!keep.Contains(list[i])) list.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < list.Count && ReferenceEquals(list[i], wanted[i])) continue;
            var at = list.IndexOf(wanted[i]);
            if (at < 0) list.Insert(i, wanted[i]); else list.Move(at, i);
        }
    }

    // What mods need

    internal IReadOnlyList<Requirement> RequirementsOf(Mod mod) => checks.RequirementsOf(mod, main.Mods, main.LaunchMode);
    internal bool SteamKnows(Mod mod) => steam.Of(mod) is not null;
    internal IEnumerable<Mod> NeededBy(Mod mod) =>
        mod.WorkshopId is null ? [] : main.Mods.Where(m => m.Folder != mod.Folder && checks.RequiredIds(m).Any(id => CommunityRules.BuiltIn.Covers(mod.WorkshopId, id)));
    internal string? ReasonFor(Mod mod) => reasons.GetValueOrDefault(mod.Folder);

    /// <summary>What is known from Steam, or null once every mod was looked up.</summary>
    public string? SteamText
    {
        get
        {
            var ask = main.Mods.Count(m => m.WorkshopId is { Length: > 0 } && !SteamKnows(m));
            return ask == 0 ? null : $"{(ask == 1 ? "1 mod hasn't" : $"{ask} mods haven't")} been checked for required mods.";
        }
    }

    private CancellationTokenSource? steamCheck;

    /// <summary>The button starts the lookup, shows how far it is, and stops it.</summary>
    [ObservableProperty] public partial string CheckText { get; private set; } = CheckIdle;
    private const string CheckIdle = "Check required mods";

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CheckSteam()
    {
        if (steamCheck is not null) { steamCheck.Cancel(); return; }
        using var stop = steamCheck = new CancellationTokenSource();
        RequirementCheck? result = null;
        var waiting = 0;
        try
        {
            var ask = steam.Waiting(order.OrderByDescending(m => m.Enabled));
            waiting = ask.Count;
            if (waiting > 0) CheckText = $"Stop checking (0 of {waiting})";
            result = await steam.Check(ask, (done, resting) => { CheckText = $"{(resting ? "Steam wants a break" : "Stop checking")} ({done} of {waiting})"; if (!resting) ShowChecks(); }, stop.Token);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { main.Notice = new Notice(e.Message); }
        finally { steamCheck = null; CheckText = CheckIdle; }
        ShowChecks();
        if (result is null) return;
        var missing = rows.Values.Count(r => r.Enabled && r.Requirements.Any(q => !q.IsFine));
        var found = missing switch
        {
            0 => "Every mod that is on has what it needs.",
            1 => "1 mod is missing something it needs.",
            _ => $"{missing} mods are missing something they need.",
        };
        main.Notice = new Notice(result.Checked == waiting ? found : $"Checked {result.Checked} of {waiting}. {result.Problem}".TrimEnd());
    }

    // Load order

    /// <summary>The order on screen isn't the one the game uses yet.</summary>
    public bool OrderChanged => main.Order.Differs(order);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReviewing), nameof(ReviewText))]
    public partial IReadOnlyList<RenameRow>? Review { get; private set; }
    public bool IsReviewing => Review is not null;
    public string ReviewText => $"Isaac loads mods by name, so {Review?.Count} {(Review?.Count == 1 ? "name gets" : "names get")} a new number in front. Only the name in each mod's metadata.xml changes. The original names are kept, and Backups can put them back.";

    private void Rearrange(IReadOnlyList<string>? next)
    {
        edited = next;
        order = edited is null ? main.Order.Chosen(main.Mods) : LoadOrder.Arrange(main.Mods, edited);
        ShowChecks();
    }

    /// <summary>Moves a mod so it loads right before another, or after all mods that are on.</summary>
    internal bool Move(ModRow row, ModRow? before)
    {
        if (row == before) return false;
        if (!main.Order.CanMove(row.Mod)) { main.Notice = new Notice($"{row.Name} can't be moved, because its name can't be changed."); return false; }
        var folders = order.Select(m => m.Folder).ToList();
        folders.Remove(row.Mod.Folder);
        var at = before is not null ? folders.IndexOf(before.Mod.Folder)
            : folders.FindLastIndex(f => rows[f].Enabled) + 1;
        folders.Insert(at, row.Mod.Folder);
        Rearrange(folders);
        return true;
    }

    [RelayCommand]
    private void Earlier(ModRow row) => Step(row, -1);
    [RelayCommand]
    private void Later(ModRow row) => Step(row, 1);

    private void Step(ModRow row, int by)
    {
        var on = order.Where(m => m.Enabled).Select(m => rows[m.Folder]).ToList();
        var to = on.IndexOf(row) + by;
        if (!row.Enabled || to < 0 || to >= on.Count) return;
        Move(row, by < 0 ? on[to] : on.ElementAtOrDefault(to + 1));
    }

    /// <summary>A row was dragged to a list.</summary>
    internal void Drop(ModRow row, bool toOn, ModRow? before)
    {
        if (!toOn) { if (row.Enabled) row.Enabled = false; return; }
        if (!row.Enabled)
        {
            row.Enabled = true;
            if (!row.Enabled) return;   // refused
        }
        else if (SortOn != OnSort.LoadOrder) { main.Notice = new Notice("Sort this list by load order first, then drag."); return; }
        if (SortOn == OnSort.LoadOrder) Move(row, before);
    }

    [RelayCommand]
    private void SortForMe()
    {
        var was = edited;
        var result = Sorter.Sort(order, CommunityRules.BuiltIn, checks.RequiredIds, main.Order.OriginalName);
        reasons = result.Reasons;
        var same = result.Order.Select(m => m.Folder).SequenceEqual(order.Select(m => m.Folder));
        Rearrange([.. result.Order.Select(m => m.Folder)]);
        SortOn = OnSort.LoadOrder;
        main.Notice = same ? new Notice("This order is already fine.")
            : new Notice("Sorted. Nothing is saved until you review it." + (result.Dropped.Count > 0 ? $" {result.Dropped.Count} rules contradict each other and were skipped." : ""), () => Rearrange(was));
    }

    [RelayCommand]
    private void OpenReview()
    {
        main.Notice = null;   // its Undo could change the order under review
        Review = Changes();
    }

    private List<RenameRow> Changes() => [.. main.Order.Plan(order).Select(r => new RenameRow(r.From, r.To))];

    [RelayCommand]
    private void CloseReview() => Review = null;

    [RelayCommand]
    private void DiscardOrder()
    {
        var was = order.Select(m => m.Folder).ToList();
        if (!main.Try(() => main.Order.KeepCurrent(main.Mods))) return;
        Rearrange(null);
        main.Notice = new Notice("Kept the order the game uses now.", () => Rearrange(was));
    }

    [RelayCommand]
    private void SaveOrder()
    {
        if (Review is not null && !Changes().SequenceEqual(Review))
        {
            OpenReview();
            main.Notice = new Notice("Your mods changed while this was open. Look at the new list first.");
            return;
        }
        Review = null;
        var plan = main.Order.Plan(order);
        Rename(plan, [.. order.Select(m => m.Folder)], "Load order saved.");
    }

    internal void RestoreNames() => Rename(main.Order.PlanOriginalNames(main.Mods), [], "Every mod has its original name again.");
    internal bool HasOwnNames => main.Order.PlanOriginalNames(main.Mods).Count > 0;

    private void Rename(IReadOnlyList<Rename> plan, IReadOnlyList<string> next, string done)
    {
        Action? undo = null;
        var worked = main.Try(() => undo = main.Order.Apply(plan, next));
        if (worked) edited = null;
        main.Refresh();
        if (worked) main.Notice = new Notice(done, () => { main.Try(undo!); edited = null; main.Refresh(); });
    }

    // Profiles

    /// <summary>Only replaced when the names change, because a dropdown resets itself on a new list.</summary>
    public IReadOnlyList<string> Profiles { get; private set; } = [];
    private Profile? Current => profiles.FirstOrDefault(p => p.Name.Equals(main.Settings.LastProfile, StringComparison.OrdinalIgnoreCase));
    public bool HasProfile => Current is not null;

    /// <summary>Choosing a profile switches to it. If that fails, the old one stays selected.</summary>
    public string? SelectedProfile
    {
        get => Current?.Name;
        set
        {
            if (updating) return;   // the dropdown reacting to a new list, not a choice
            if (value is not null && value != Current?.Name && profiles.FirstOrDefault(p => p.Name == value) is { } profile) SwitchTo(profile);
            OnPropertyChanged();
        }
    }

    /// <summary>The mods that are on, their order or the launch mode no longer match the selected profile.</summary>
    public bool ProfileChanged => Current is { } p && (p.Mode != main.LaunchMode ||
        !main.Mods.Where(m => m.Enabled).Select(m => m.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase)
            .SetEquals(p.EnabledFolders.Intersect(main.Mods.Select(m => m.Folder), StringComparer.OrdinalIgnoreCase))
        || !OrderOfOn(order).SequenceEqual(OrderOfOn(LoadOrder.Arrange(main.Mods, p.Order)), StringComparer.OrdinalIgnoreCase));

    private static IEnumerable<string> OrderOfOn(IReadOnlyList<Mod> mods) => mods.Where(m => m.Enabled).Select(m => m.Folder);

    internal void ProfileMayHaveChanged()
    {
        OnPropertyChanged(nameof(ProfileChanged));
        OnPropertyChanged(nameof(HasProfile));
    }

    private void SwitchTo(Profile profile)
    {
        var (before, beforeName) = (Snapshot(""), main.Settings.LastProfile);
        ApplyResult? result = null;
        if (!Apply(profile, profile.Name, r => result = r)) return;
        var text = $"Switched to {profile.Name}. {result!.TurnedOn} turned on, {result.TurnedOff} turned off.";
        if (result.Missing.Count > 0) text += $" Not installed: {string.Join(", ", result.Missing.Take(3))}{(result.Missing.Count > 3 ? $" and {result.Missing.Count - 3} more" : "")}.";
        main.Notice = new Notice(text, () => Apply(before, beforeName, _ => { }));
    }

    private bool Apply(Profile profile, string? nameAfter, Action<ApplyResult> done)
    {
        main.Refresh();   // mods may have been added or removed since the last scan
        var worked = main.Try(() => done(store.Apply(profile, main.Mods)));
        if (worked)
        {
            main.Remember(s => s with { LastProfile = nameAfter });
            main.LaunchMode = profile.Mode;
            edited = profile.Order;   // shown as unsaved if it isn't the game's order
        }
        main.Refresh();
        return worked;
    }

    private Profile Snapshot(string name) => new(name, [.. main.Mods.Where(m => m.Enabled).Select(m => m.Folder)], [.. order.Select(m => m.Folder)], main.LaunchMode);

    [RelayCommand]
    private void SaveAsNew()
    {
        var name = NewProfileName.Trim();
        if (name.Length == 0) { main.Notice = new Notice("Give the profile a name first."); return; }
        if (profiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            main.Notice = new Notice($"There is already a profile called {name}.");
            return;
        }
        if (!main.Try(() => store.Save(Snapshot(name)))) return;
        NewProfileName = "";
        main.Remember(s => s with { LastProfile = name });
        Update();
        main.Notice = new Notice($"Saved {name}.");
    }

    [RelayCommand]
    private void SaveChanges()
    {
        if (Current is not { } old) return;
        Store(Snapshot(old.Name));
        main.Notice = new Notice($"Saved {old.Name}.", () => Store(old));
    }

    [RelayCommand]
    private void DeleteProfile()
    {
        if (Current is not { } old) return;
        if (!main.Try(() => store.Delete(old.Name))) return;
        Update();
        main.Notice = new Notice($"Deleted {old.Name}. Your mods stay as they are.", () => Store(old));
    }

    private void Store(Profile profile) { main.Try(() => store.Save(profile)); Update(); }
}
