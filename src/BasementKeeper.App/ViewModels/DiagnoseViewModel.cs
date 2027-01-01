using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

/// <param name="Cause">What may be behind it, or null.</param>
public sealed record FindingRow(Finding Finding, string? Cause = null, bool CanReinstall = false)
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
    public CrashFinderViewModel Crash { get; } = new(main);
    public IReadOnlyList<FindingRow> Findings { get; private set; } = [];
    public bool HasLog => main.Report is not null;
    private bool LogIsEmpty => main.Report is { Started: null, GameVersion: null, Findings.Count: 0 };
    public bool AllClear => HasLog && !LogIsEmpty && Findings.Count == 0;

    public string Summary => main.LogIsLocked ? "The log can't be read right now."
        : LogIsEmpty ? "The log is empty. Play once, then this page shows what broke."
        : main.Report is not { } report
        ? "No log yet. Play once, then this page shows what broke."
        : (report.Started is { } at ? $"Your last run, {Words.Time(at)}." : "Your last run.") + Findings.Count switch
        {
            0 => "",
            1 => " 1 problem needs a decision.",
            var n => $" {n} problems need a decision.",
        };

    internal void Update()
    {
        List<FindingRow> next = [.. main.Problems.Select(f => new FindingRow(f, CauseOf(f), f.Mod is { } mod && main.Paths is { } paths && ModReinstaller.HasCopy(paths, mod)))];
        if (!Findings.SequenceEqual(next)) Findings = next;
        OnPropertyChanged("");
        Crash.Update();
    }

    private string? CauseOf(Finding finding)
    {
        if (finding.Mod is not { } mod) return null;
        if (main.ModsPage.RequirementsOf(mod).FirstOrDefault(r => r.State != RequirementState.On) is { } need)
            return $"Possible cause: it needs {need.Title}, which is {(need.State == RequirementState.Off ? "off" : "not installed")}.";
        return main.Report is { Repentogon: true, Started: { } run } && main.RepentogonPage.Install is { } install && install.Since <= run && run - install.Since < TimeSpan.FromDays(14)
            ? $"Possible cause: REPENTOGON changed{(install.Version.Length > 0 ? $" to {install.Version}" : "")} on {Words.Day(install.Since)}, and this mod may not support it yet. That link is a guess. The error itself is from your log."
            : null;
    }

    [RelayCommand]
    private async Task Reinstall(FindingRow row)
    {
        if (row.Finding.Mod is not { } mod || main.Paths is not { } paths) return;
        Action? undo = null;
        Exception? problem = null;
        await Task.Run(() =>
        {
            try { undo = main.Reinstaller.Reinstall(paths, mod); }
            catch (Exception e) when (e is GameRunningException or IOException or UnauthorizedAccessException) { problem = e; }
        });
        main.Refresh();
        main.Notice = problem is not null ? new Notice($"{mod.DisplayName} wasn't reinstalled. {problem.Message}")
            : new Notice($"{mod.DisplayName} has fresh files from Steam. Play again to see if it works.", () => { main.Try(undo!); main.Refresh(); });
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
        try { await main.Services.Dialogs.CopyText(text.ToString()); }
        catch (Exception)   // another program can hold the clipboard
        {
            main.Notice = new Notice("The report couldn't be copied. Try again.");
            return;
        }
        main.Notice = new Notice("Report copied. Your Windows name and folders are left out.");
    }

    // A drive ("C:\") or network ("\\server") path. "https://" is neither.
    private const string Start = @"(?:(?<![A-Za-z])[A-Za-z]:[\\/]|(?<![\\/:\w])[\\/]{2}(?=\w))";

    [GeneratedRegex(Start + @"[^\r\n]*?[\\/]+(?=mods[\\/])", RegexOptions.IgnoreCase)]
    private static partial Regex BeforeMods();
    [GeneratedRegex(@"(?<=[\\/]Users[\\/]+)[^\\/:\r\n""']+", RegexOptions.IgnoreCase)]
    private static partial Regex UserFolder();
    [GeneratedRegex(Start + @"[\\/]*(?:[^\\/:\r\n""]+[\\/]+)*")]
    private static partial Regex AnyFolder();

    /// <summary>Keeps "mods/name/main.lua:12" but drops drive, folders and the Windows user name.</summary>
    internal static string WithoutPaths(string line)
    {
        line = AnyFolder().Replace(UserFolder().Replace(BeforeMods().Replace(line, ""), "user"), "");
        foreach (var name in new[] { Environment.UserName, Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) })
            if (name.Length > 0) line = Regex.Replace(line, $@"(?<!\w){Regex.Escape(name)}(?!\w)", "user", RegexOptions.IgnoreCase);
        return line;
    }
}

internal static class Words
{
    public static string Day(DateTimeOffset at) => at.ToLocalTime().ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
    /// <summary>English on purpose, because the rest of the app is.</summary>
    public static string Time(DateTimeOffset at) => at.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);
}
