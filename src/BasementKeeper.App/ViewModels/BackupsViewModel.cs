using BasementKeeper.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BasementKeeper.App.ViewModels;

public sealed record BackupRow(SaveBackup Backup)
{
    public bool Manual => Backup.Manual;
    public string Title => Words.Time(Backup.When);
    public string Detail => $"{(Backup.BeforeRestore ? "Made before restoring" : Manual ? "Made by you" : "Made before playing")}, {Backup.FileCount} {(Backup.FileCount == 1 ? "file" : "files")}{(Backup.HasMainSaves ? "" : ", without your main saves")}{(Backup.HasRun ? ", with an unfinished run" : "")}";
}

public sealed partial class BackupsViewModel(MainViewModel main) : ObservableObject
{
    public IReadOnlyList<BackupRow> Backups { get; private set; } = [];
    public string Intro => main.Settings.BackUpOnPlay ? "Your saves are copied each time you press Play." : "Copies before playing are switched off in Settings.";
    public string Keeping => $"Each backup has your Isaac and REPENTOGON saves in it, and you can restore all of it or only the unfinished run. The newest {main.Settings.BackupsToKeep} automatic backups are kept. Other backups are never deleted.";
    public bool NoBackups => Backups.Count == 0;
    public IReadOnlyList<string> Accounts { get; private set; } = [];
    public bool SeveralAccounts => Accounts.Count > 1;
    public bool NeedsAccount => SeveralAccounts && Account is null;

    public string? Account
    {
        get => Accounts.Count == 1 ? Accounts[0] : Accounts.FirstOrDefault(a => a == main.Settings.SteamAccountId);
        set
        {
            if (value is null || value == Account) return;
            main.Remember(s => s with { SteamAccountId = value });
            OnPropertyChanged("");
        }
    }

    internal void Update()
    {
        Backups = [.. main.Saves.All().Select(b => new BackupRow(b))];
        var found = main.Paths is null ? [] : main.Saves.FindAccounts(main.Paths);
        if (!found.SequenceEqual(Accounts)) Accounts = found;
        OnPropertyChanged("");
    }

    /// <summary>The backup that is about to be restored.</summary>
    [ObservableProperty] public partial BackupRow? Chosen { get; private set; }
    public bool ChosenHasRun => Chosen?.Backup.HasRun == true;
    partial void OnChosenChanged(BackupRow? value) => OnPropertyChanged(nameof(ChosenHasRun));

    [RelayCommand]
    private void Choose(BackupRow row) => Chosen = row;
    [RelayCommand]
    private void CancelRestore() => Chosen = null;
    [RelayCommand]
    private void RestoreRun() => Restore(onlyRun: true);
    [RelayCommand]
    private void RestoreAll() => Restore(onlyRun: false);

    private void Restore(bool onlyRun)
    {
        if (Chosen is not { } row || main.Paths is not { } paths) return;
        if (NeedsAccount) { main.Notice = new Notice("Choose your Steam account first."); return; }
        if (main.LauncherIsOpen()) return;   // Steam copies saves to its cloud when that closes
        SaveBackup? before = null;
        var done = main.Try(() => before = main.Saves.Restore(paths, Account, row.Backup, onlyRun));
        Chosen = null;
        main.Refresh();
        if (done) main.Notice = new Notice(onlyRun ? "Your unfinished run is back from the dead. Play with the same mods as then, or Isaac deletes it again." : $"Your saves are back as they were on {row.Title}.",
            before is null ? null : () => { main.Try(() => main.Saves.Restore(paths, Account, before, onlyRun: false)); main.Refresh(); });
    }

    [RelayCommand]
    private void BackUpNow()
    {
        if (main.Paths is not { } paths) return;
        if (NeedsAccount) { main.Notice = new Notice("Choose your Steam account first."); return; }
        SaveBackup? made = null;
        if (!main.Try(() => made = main.Saves.Create(paths, Account, manual: true))) return;
        Update();
        main.Notice = new Notice(made switch
        {
            null => "No Isaac saves were found.",
            { HasMainSaves: false } => "Only REPENTOGON's extra data was backed up. Your main saves were not found.",
            _ => "Saves backed up.",
        });
    }

    public bool HasNumberedNames => main.ModsPage.HasOwnNames;

    [RelayCommand]
    private void RestoreNames() => main.ModsPage.RestoreNames();

    [RelayCommand]
    private void OpenFolder() => main.Try(() =>
    {
        Directory.CreateDirectory(main.Saves.Folder);
        main.Services.Dialogs.Open(main.Saves.Folder);
    });
}
