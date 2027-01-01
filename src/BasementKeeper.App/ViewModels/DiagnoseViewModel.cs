using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed record FindingRow(Finding Finding)
{
    public string Title => Finding.Mod?.DisplayName ?? Finding.ReportedName ?? "Unknown mod";
    public string? ThumbnailPath => Finding.Mod?.ThumbnailPath;
    public string Letter => Title.FirstOrDefault(char.IsLetterOrDigit, '?').ToString().ToUpperInvariant();
    public string Headline => Finding.Kind == FailureKind.DidNotLoad ? "Did not load" : "Loaded, then kept failing";
    public string Explanation => Finding.Kind == FailureKind.DidNotLoad
        ? "It stopped while starting, so it wasn't working properly in your last run."
        : $"It threw {Finding.Count.ToString("N0", CultureInfo.InvariantCulture)} {(Finding.Count == 1 ? "error" : "errors")} in your last run. Parts of it may still work.";
    public string Evidence => Finding switch
    {
        { Sureness: Sureness.Certain, Mod: not null } => "The log names a file in this mod.",
        { Sureness: Sureness.Certain } => "The log names this mod's folder, but it isn't installed any more.",
        { Sureness: Sureness.Likely } => "The log only gives a name, so this is probably the right mod.",
        _ => "The log gives a name that doesn't match one of your mods.",
    };
    public string LogLine => DiagnoseViewModel.WithoutPaths(Finding.SampleLine);
    public bool CanTurnOff => Finding.Mod is not null;
}

public sealed partial class DiagnoseViewModel(MainViewModel main) : ObservableObject
{
    public IReadOnlyList<FindingRow> Findings { get; private set; } = [];
    public bool HasLog => main.Report is not null;
    public bool AllClear => HasLog && Findings.Count == 0;

    public string Summary => main.Report is not { } report
        ? "No log yet. Play once, then this page shows what broke."
        : (report.Started is { } at ? $"Your last run, {Words.Time(at)}." : "Your last run.") + Findings.Count switch
        {
            0 => "",
            1 => " 1 problem needs a decision.",
            var n => $" {n} problems need a decision.",
        };

    internal void Update()
    {
        if (!Findings.Select(f => f.Finding).SequenceEqual(main.Problems)) Findings = [.. main.Problems.Select(f => new FindingRow(f))];
        OnPropertyChanged("");
    }

    [RelayCommand]
    private void TurnOff(FindingRow row) { if (row.Finding.Mod is { } mod) main.SetEnabled(mod, false); }

    [RelayCommand]
    private void Ignore(FindingRow row)
    {
        var run = main.Report?.Started;
        if (!main.Try(() => main.Ignored.Ignore(run, row.Finding))) return;
        main.Refresh();
        main.Notice = new Notice($"Ignoring {row.Title} until your next run.", () => { main.Try(() => main.Ignored.Restore(row.Finding)); main.Refresh(); });
    }

    [RelayCommand]
    private async Task CopyReport()
    {
        if (main.Report is not { } report) return;
        var text = new StringBuilder()
            .AppendLine($"Isaac {report.GameVersion ?? "(unknown version)"}, {(report.Repentogon ? "with REPENTOGON" : "without REPENTOGON")}")
            .AppendLine($"{main.Mods.Count(m => m.Enabled)} of {main.Mods.Count} mods on");
        foreach (var f in report.Findings)
        {
            var row = new FindingRow(f);
            text.AppendLine().AppendLine($"{row.Title} ({f.Mod?.WorkshopId ?? "no Workshop ID"}): {row.Headline.ToLowerInvariant()}, {f.Count}x").AppendLine($"  {row.LogLine}");
        }
        await main.Services.Dialogs.CopyText(text.ToString());
        main.Notice = new Notice("Report copied. Your Windows name and folders are left out.");
    }

    [GeneratedRegex(@"[A-Za-z]:[\\/][^\r\n]*?[\\/](?=mods[\\/])", RegexOptions.IgnoreCase)]
    private static partial Regex BeforeMods();
    [GeneratedRegex(@"[A-Za-z]:[\\/](?:[^\\/:\r\n""]+[\\/])*")]
    private static partial Regex AnyFolder();

    /// <summary>Keeps "mods/name/main.lua:12" but drops drive, folders and with them the Windows user name.</summary>
    internal static string WithoutPaths(string line) => AnyFolder().Replace(BeforeMods().Replace(line, ""), "");
}

internal static class Words
{
    /// <summary>English on purpose, because the rest of the app is.</summary>
    public static string Time(DateTimeOffset at) => at.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);
}
