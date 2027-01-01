using System.Globalization;
using System.Text.RegularExpressions;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed record RequirementRow(Requirement Requirement)
{
    public string Title => Requirement.Title;
    public bool IsFine => Requirement.State == RequirementState.On;
    public string State => Requirement.State switch { RequirementState.On => "On", RequirementState.Off => "Off", _ => "Not installed" };
    public string? Fix => Requirement.State switch { RequirementState.Off => "Turn on", RequirementState.Missing => "Get it", _ => null };
    public string SpokenFix => $"{Fix} {Title}";
}

public sealed record IssueRow(string Text, bool IsBad);

public sealed partial class ModRow(MainViewModel main, Mod mod) : ObservableObject
{
    private Mod mod = mod;
    private Finding? problem;
    private IReadOnlyList<Issue> issues = [];
    private int place;

    internal Mod Mod => mod;
    public string Name => mod.DisplayName;
    public string? ThumbnailPath => mod.ThumbnailPath;
    public string Letter => mod.DisplayName.FirstOrDefault(char.IsLetterOrDigit, '?').ToString().ToUpperInvariant();
    /// <summary>Place in the load order among the mods that are on.</summary>
    public string Number => mod.Enabled ? place.ToString(CultureInfo.CurrentCulture) : "";
    public string Version => mod.Version.Length > 0 ? mod.Version : "Not listed";
    public string Kind => mod.HasLua ? "Runs code" : "Art or sound only";
    public string? WorkshopLink => mod.WorkshopId is { Length: > 0 } id && id.All(char.IsAsciiDigit) ? $"steam://url/CommunityFilePage/{id}" : null;
    public bool IsBroken => problem is not null;
    public bool HasWarning => IsBroken || issues.Count > 0 || mod.Problem is not null;
    public bool IsBad => IsBroken || issues.Any(i => i.Level != IssueLevel.Note) || mod.Problem is not null;
    public bool IsOnlyNote => HasWarning && !IsBad;

    /// <summary>The worst warning in a few words, or the version.</summary>
    public string Line
    {
        get
        {
            var all = (problem is null ? [] : new[] { new FindingRow(problem).Headline }).Concat(mod.Problem is { } p ? [p] : []).Concat(issues.Select(i => i.Short)).ToList();
            return all.Count switch { 0 => mod.Version.Length > 0 ? $"Version {mod.Version}" : "", 1 => all[0], var n => $"{all[0]}, and {n - 1} more" };
        }
    }

    public IReadOnlyList<IssueRow> Issues => [.. (problem is null ? [] : new[] { new IssueRow($"{new FindingRow(problem).Headline}. {new FindingRow(problem).Explanation}", true) })
        .Concat(mod.Problem is { } p ? [new IssueRow(p, true)] : [])
        .Concat(issues.Where(i => i.Other is null && i.MissingId is null || !Requirements.Any(r => !r.IsFine && (r.Requirement.Id == i.MissingId || r.Requirement.Mod == i.Other)))
            .Select(i => new IssueRow(i.Text, i.Level != IssueLevel.Note)))];
    public bool HasIssues => Issues.Count > 0;
    public IReadOnlyList<RequirementRow> Requirements => [.. main.ModsPage.RequirementsOf(mod).Select(r => new RequirementRow(r))];
    public bool HasRequirements => Requirements.Count > 0;
    public bool AskSteamFirst => WorkshopLink is not null && !main.ModsPage.SteamKnows(mod);
    public string NeededByText => string.Join(", ", main.ModsPage.NeededBy(mod).Select(m => m.DisplayName));
    public bool IsNeeded => NeededByText.Length > 0;
    public string? PlaceReason => mod.Enabled ? main.ModsPage.ReasonFor(mod) : null;

    public string About => PlainText(mod.Description) is { Length: > 0 } text ? text : "No description in this mod.";
    public string SpokenName => $"{Name}, {(mod.Enabled ? $"on, number {place}" : "off")}{(HasWarning ? $", {Line}" : "")}";
    public string ToggleText => mod.Enabled ? "Turn off" : "Turn on";

    public bool Enabled
    {
        get => mod.Enabled;
        set
        {
            if (value != mod.Enabled) main.SetEnabled(mod, value);
            OnPropertyChanged();   // puts the heart back if the change was refused
        }
    }

    [RelayCommand]
    private void Switch() => Enabled = !Enabled;

    internal void Update(Mod current, Finding? currentProblem, IReadOnlyList<Issue> currentIssues, int currentPlace)
    {
        (mod, problem, issues, place) = (current, currentProblem, currentIssues, currentPlace);
        OnPropertyChanged("");   // everything
    }

    internal bool Contains(string word) => mod.DisplayName.Contains(word, StringComparison.CurrentCultureIgnoreCase)
        || mod.Tags.Any(t => t.Contains(word, StringComparison.CurrentCultureIgnoreCase));

    [GeneratedRegex(@"\[/?[a-z0-9*]+(=[^\]]*)?\]|https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Markup();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    private static string PlainText(string steamText)
    {
        var text = Spaces().Replace(Markup().Replace(steamText, " "), " ").Trim();
        return text.Length <= 400 ? text : text[..400].TrimEnd() + "...";
    }
}
