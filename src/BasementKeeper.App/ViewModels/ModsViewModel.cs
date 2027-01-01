using System.Collections.ObjectModel;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public enum ModFilter { All, On, Off, Broken }

public sealed partial class ModsViewModel(MainViewModel main) : ObservableObject
{
    private readonly Dictionary<string, ModRow> rows = new(StringComparer.OrdinalIgnoreCase);
    private readonly ProfileStore store = new(main.Services.DataDir, main.Toggler);
    private IReadOnlyList<Profile> profiles = [];
    private bool updating, toldAboutDamage;
    private readonly HashSet<ModRow> justSwitched = [];   // stay listed, so a double click can't hit the next mod

    /// <summary>The same collection for as long as the app runs, so the list keeps its scroll position.</summary>
    public ObservableCollection<ModRow> Visible { get; } = [];
    public bool NothingMatches => Visible.Count == 0 && main.Mods.Count > 0;
    public bool NoMods => main.Mods.Count == 0;
    public string Summary => $"{main.Mods.Count(m => m.Enabled)} of {main.Mods.Count} are on.";
    public bool HasProblems => main.ProblemCount > 0;
    public string ProblemText => main.ProblemCount == 1 ? "1 mod broke in your last run." : $"{main.ProblemCount} mods broke in your last run.";

    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial ModFilter Filter { get; set; }
    [ObservableProperty] public partial ModRow? Selected { get; set; }
    [ObservableProperty] public partial string NewProfileName { get; set; } = "";

    partial void OnQueryChanged(string value) => ForgetSwitched();
    partial void OnFilterChanged(ModFilter value) { ForgetSwitched(); TellChips(); }

    [RelayCommand]
    private void ClearSearch() { Query = ""; Filter = ModFilter.All; }

    // One choice out of four. Radio buttons switch the others off themselves.
    public bool ShowAll { get => Filter == ModFilter.All; set { if (value) Filter = ModFilter.All; } }
    public bool ShowOn { get => Filter == ModFilter.On; set { if (value) Filter = ModFilter.On; } }
    public bool ShowOff { get => Filter == ModFilter.Off; set { if (value) Filter = ModFilter.Off; } }
    public bool ShowBroken { get => Filter == ModFilter.Broken; set { if (value) Filter = ModFilter.Broken; } }

    private void TellChips()
    {
        foreach (var chip in new[] { nameof(ShowAll), nameof(ShowOn), nameof(ShowOff), nameof(ShowBroken) }) OnPropertyChanged(chip);
    }

    [RelayCommand]
    private void OpenInSteam(ModRow row) { if (row.WorkshopLink is { } link) main.Try(() => main.Services.Dialogs.Open(link)); }

    internal void Update()
    {
        var problems = main.Problems.Where(f => f.Mod is not null).ToDictionary(f => f.Mod!.Folder, StringComparer.OrdinalIgnoreCase);
        foreach (var gone in rows.Keys.Except(main.Mods.Select(m => m.Folder), StringComparer.OrdinalIgnoreCase).ToList()) rows.Remove(gone);
        foreach (var mod in main.Mods)
        {
            if (!rows.TryGetValue(mod.Folder, out var row)) rows[mod.Folder] = row = new ModRow(main, mod);
            row.Update(mod, problems.GetValueOrDefault(mod.Folder));
        }
        profiles = store.All();
        if (store.DamagedCopy is { } copy && !toldAboutDamage)
        {
            toldAboutDamage = true;
            main.Notice = new Notice($"Your profiles file was damaged, so its profiles are gone from the list. It was kept as {Path.GetFileName(copy)}.");
        }
        var names = profiles.Select(p => p.Name).ToList();
        if (!names.SequenceEqual(Profiles)) Profiles = names;
        ShowMatching();
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ProblemText));
        OnPropertyChanged(nameof(NoMods));
        updating = true;
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(SelectedProfile));
        updating = false;
        ProfileMayHaveChanged();
    }

    internal void KeepVisible(ModRow row) => justSwitched.Add(row);
    internal void ForgetSwitched() { justSwitched.Clear(); ShowMatching(); }

    private void ShowMatching()
    {
        var words = Query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wanted = main.Mods.Select(m => rows[m.Folder]).Where(r => (r.Matches(Filter) || justSwitched.Contains(r)) && words.All(r.Contains)).ToList();
        var keep = wanted.ToHashSet();
        for (var i = Visible.Count - 1; i >= 0; i--) if (!keep.Contains(Visible[i])) Visible.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Visible.Count && ReferenceEquals(Visible[i], wanted[i])) continue;
            var at = Visible.IndexOf(wanted[i]);
            if (at < 0) Visible.Insert(i, wanted[i]); else Visible.Move(at, i);
        }
        if (Selected is null || !rows.ContainsValue(Selected)) Selected = Visible.FirstOrDefault(r => r.IsBroken) ?? Visible.FirstOrDefault();
        OnPropertyChanged(nameof(NothingMatches));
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

    /// <summary>The mods that are on, or the launch mode, no longer match the selected profile.</summary>
    public bool ProfileChanged => Current is { } p && (p.Mode != main.LaunchMode ||
        !main.Mods.Where(m => m.Enabled).Select(m => m.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase)
            .SetEquals(p.EnabledFolders.Intersect(main.Mods.Select(m => m.Folder), StringComparer.OrdinalIgnoreCase)));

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
        }
        main.Refresh();
        return worked;
    }

    private Profile Snapshot(string name) => new(name, [.. main.Mods.Where(m => m.Enabled).Select(m => m.Folder)],
        [.. main.Mods.OrderBy(m => m.Name, StringComparer.Ordinal).Select(m => m.Folder)], main.LaunchMode);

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
