using System.Text.RegularExpressions;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed partial class ModRow(MainViewModel main, Mod mod) : ObservableObject
{
    private Mod mod = mod;
    private Finding? problem;

    public string Name => mod.DisplayName;
    public string? ThumbnailPath => mod.ThumbnailPath;
    public string Letter => mod.DisplayName.FirstOrDefault(char.IsLetterOrDigit, '?').ToString().ToUpperInvariant();
    public string StatusText => (mod.Enabled ? "On" : "Off") + (mod.Version.Length > 0 ? $", version {mod.Version}" : "");
    public string Version => mod.Version.Length > 0 ? mod.Version : "Not listed";
    public string Kind => mod.HasLua ? "Runs code" : "Art or sound only";
    public string? WorkshopLink => mod.WorkshopId is { Length: > 0 } id && id.All(char.IsAsciiDigit) ? $"steam://url/CommunityFilePage/{id}" : null;
    public bool IsBroken => problem is not null;
    public string? ProblemTitle => problem is null ? null : new FindingRow(problem).Headline;
    public string About => problem is not null ? new FindingRow(problem).Explanation
        : mod.Problem ?? (PlainText(mod.Description) is { Length: > 0 } text ? text : "No description in this mod.");
    public string SpokenName => $"{Name}, {(mod.Enabled ? "on" : "off")}{(IsBroken ? ", broken" : "")}";
    public string ToggleText => mod.Enabled ? "Turn off" : "Turn on";

    public bool Enabled
    {
        get => mod.Enabled;
        set
        {
            if (value != mod.Enabled) { main.ModsPage.KeepVisible(this); main.SetEnabled(mod, value); }
            OnPropertyChanged();   // puts the heart back if the change was refused
        }
    }

    [RelayCommand]
    private void Switch() => Enabled = !Enabled;

    internal void Update(Mod current, Finding? currentProblem)
    {
        (mod, problem) = (current, currentProblem);
        OnPropertyChanged("");   // everything
    }

    internal bool Matches(ModFilter filter) => filter switch
    {
        ModFilter.On => mod.Enabled,
        ModFilter.Off => !mod.Enabled,
        ModFilter.Broken => IsBroken,
        _ => true,
    };

    internal bool Contains(string word) => mod.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase)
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
