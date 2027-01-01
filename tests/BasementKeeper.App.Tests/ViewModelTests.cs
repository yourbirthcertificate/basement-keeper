using BasementKeeper.App.ViewModels;
using BasementKeeper.Core;
using BasementKeeper.Core.Tests;

namespace BasementKeeper.App.Tests;

public sealed class FakeDialogs : IDialogs
{
    public string? Folder, File, Copied, Opened;
    public int Asked;
    public bool Fails;
    public Task<string?> PickFolder(string title) { Asked++; return Fails ? throw new TimeoutException() : Task.FromResult(Folder); }
    public Task<string?> PickProgram(string title) { Asked++; return Fails ? throw new TimeoutException() : Task.FromResult(File); }
    public Task CopyText(string text) { Copied = text; return Fails ? throw new TimeoutException() : Task.CompletedTask; }
    public void Open(string target) => Opened = target;
}

/// <summary>A made-up Workshop. Needs: Workshop ID to (ID, title) of what it requires.</summary>
public sealed class FakeSteam : IWorkshop
{
    public Dictionary<string, (string Id, string Title)[]> Needs { get; } = [];
    public List<string> Titles { get; } = [];
    public HashSet<string> Subscribed { get; } = [];
    public Dictionary<string, long> Likes { get; } = [];
    public List<string> Asked { get; } = [];
    public bool Down;
    public int Closed;
    public TaskCompletionSource? Wait;

    public async Task<WorkshopPage> Search(string text, WorkshopSort sort, int page)
    {
        Asked.Add($"{text}|{sort}|{page}");
        if (Wait is { } wait) await wait.Task;
        Check();
        var found = Titles.Where(t => t.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        return new WorkshopPage([.. found.Skip((page - 1) * 50).Take(50).Select(t => new WorkshopItem(t, t, null, Subscribed.Contains(t), Likes.GetValueOrDefault(t, 5)))], found.Count);
    }
    public Task SetSubscribed(string id, bool on) { Check(); if (on) Subscribed.Add(id); else Subscribed.Remove(id); return Task.CompletedTask; }
    public Task<IReadOnlyDictionary<string, IReadOnlyList<RequiredItem>>> Requirements(IReadOnlyList<string> ids)
    {
        Check();
        return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<RequiredItem>>>(ids.ToDictionary(i => i, i => (IReadOnlyList<RequiredItem>)[.. Needs.GetValueOrDefault(i, []).Select(n => new RequiredItem(n.Id, n.Title))]));
    }
    public void Close() => Closed++;
    private void Check() { if (Down) throw new WorkshopException("Start Steam first."); }
}

public static class Rows
{
    extension(ModsViewModel page)
    {
        /// <summary>Every row on the page, by name.</summary>
        public IReadOnlyList<ModRow> Visible => [.. page.On.Concat(page.Off).OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)];
    }
}

public sealed class FakeUpdates : IUpdates
{
    public string? Newer;
    public bool Installed = true, Down;
    public int Checks, Restarts;
    public bool CanUpdate => Installed;
    public Task<string?> Check() { Checks++; return Down ? throw new IOException("GitHub couldn't be reached.") : Task.FromResult(Newer); }
    public Task Download(Action<int> progress) { progress(50); return Down ? throw new IOException("The download stopped.") : Task.CompletedTask; }
    public void Restart() => Restarts++;
}

public sealed class FakeDownload : ILauncherDownload
{
    public bool Down;
    public Task<LauncherRelease> Latest() => Down ? throw new IOException("No connection.") : Task.FromResult(new LauncherRelease("v9", "https://x", 21_000_000, ""));
    public Task<string> Install(LauncherRelease release, string folder)
    {
        var path = Path.Combine(Directory.CreateDirectory(folder).FullName, "REPENTOGONLauncher.exe");
        System.IO.File.WriteAllText(path, "");
        return Task.FromResult(path);
    }
}

/// <summary>The whole app without a window, on a made-up game.</summary>
public sealed class AppUnderTest : IDisposable
{
    public FakeGame Game { get; } = new();
    public FakeProcess Isaac { get; } = new();
    public FakeProcess Launcher { get; } = new();
    public FakeDialogs Dialogs { get; } = new();
    public List<LaunchPlan> Started { get; } = [];
    public bool Installed = true;
    public string DataDir => Path.Combine(Game.Root, "data");

    public MainViewModel Open() => new(new AppServices(DataDir,
        chosen => Installed || chosen == Game.Paths.GameDir ? Game.Paths : null,
        Isaac, Launcher, TimeProvider.System, Started.Add, Dialogs, Steam, (work, then) => { work(); then(); }, () => LauncherClosed++, Download, Updates));
    public FakeUpdates Updates { get; } = new();

    public int LauncherClosed;
    public FakeDownload Download { get; } = new();
    public string AddLauncher()
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(Game.Root, "launcher")).FullName, "REPENTOGONLauncher.exe");
        System.IO.File.WriteAllText(path, "");
        new SettingsStore(DataDir).Save(new Settings(LauncherPath: path));
        return path;
    }
    public void LauncherSays(params string[] lines) => System.IO.File.WriteAllLines(Path.Combine(Game.Root, "launcher", "launcher.log"), 
        // Like the real one: an older session comes first.
        ["[INFO] [2020-01-01 10:00:00] Launcher started, version v1", "[INFO] [2020-01-01 10:00:01] [MODUPDATER] DONE: Updated Old mod to version 1", "[INFO] [2020-01-01 10:00:09] isaac-ng.exe exited with exit code 0",
            $"[INFO] [{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Launcher started, version v1", .. lines.Select(l => l.StartsWith("[ERROR]", StringComparison.Ordinal) ? l : $"[INFO] [x] {l}")]);

    public FakeSteam Steam { get; } = new();

    public void WriteLog(string started, params string[] failingFolders) =>
        System.IO.File.WriteAllLines(Path.Combine(Game.Paths.DocsDir, "log.txt"),
            [$"[INFO] - Logging started at [{started} GMT] ", .. failingFolders.Select(f =>
                $"[INFO] - Lua Debug: Error in \"MC_POST_UPDATE\" call from \"{f}\": C:/Users/someone/Steam Games/mods/{f}/main.lua:5: boom")]);

    public void AddSave(string account)
    {
        var dir = Path.Combine(Game.Paths.SteamDir!, "userdata", account, "250900", "remote");
        Directory.CreateDirectory(dir);
        System.IO.File.WriteAllText(Path.Combine(dir, "rep+persistentgamedata1.dat"), account);
    }

    public void AddRepentogonData()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Game.Paths.DocsDir, "Repentogon")).FullName;
        System.IO.File.WriteAllText(Path.Combine(dir, "x.json"), "{}");
    }

    public void Dispose() => Game.Dispose();
}

public sealed class ModsViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    static string[] Names(MainViewModel vm) => [.. vm.ModsPage.Visible.Select(r => r.Name)];

    [Fact]
    public void Search_matches_name_and_tags()
    {
        app.Game.AddMod("a", "Apple"); app.Game.AddMod("b", "Berry");
        var vm = app.Open();
        vm.ModsPage.Query = " appl ";
        Assert.Equal(["Apple"], Names(vm));
        vm.ModsPage.Query = "items";
        Assert.Equal(2, vm.ModsPage.Visible.Count);
        vm.ModsPage.Query = "zzz";
        Assert.True(vm.ModsPage.NothingMatches);
        vm.ModsPage.ClearSearchCommand.Execute(null);
        Assert.Equal(2, vm.ModsPage.Visible.Count);
    }

    [Fact]
    public void Toggle_updates_file_and_offers_undo()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.Equal("a is off", vm.Notice!.Text);
        vm.UndoCommand.Execute(null);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.True(vm.ModsPage.Visible[0].Enabled);
        Assert.Null(vm.Notice);
    }

    [Fact]
    public void Toggle_while_game_runs_keeps_state_and_shows_notice()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        app.Isaac.Running = true;
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.True(vm.ModsPage.Visible[0].Enabled);
        Assert.True(app.Game.Mod("a").Enabled);
        Assert.Equal("Close Isaac first. Nothing was changed.", vm.Notice!.Text);
        Assert.Null(vm.Notice.Undo);
    }

    [Fact]
    public void Toggle_of_deleted_mod_explains_and_removes_the_row()
    {
        var dir = app.Game.AddMod("a");
        var vm = app.Open();
        Directory.Delete(dir, true);
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.NotNull(vm.Notice);
        Assert.Empty(vm.ModsPage.Visible);
    }

    [Fact]
    public void Refresh_keeps_the_same_rows_and_selection()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        var (on, off, row) = (vm.ModsPage.On, vm.ModsPage.Off, vm.ModsPage.Visible[1]);
        vm.ModsPage.Selected = row;
        row.Enabled = false;
        Assert.Same(on, vm.ModsPage.On);
        Assert.Same(row, Assert.Single(off));
        Assert.Same(row, vm.ModsPage.Selected);
    }

    [Fact]
    public void Save_then_switch_profile_and_undo()
    {
        app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "Both"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        Assert.True(vm.ModsPage.ProfileChanged);
        vm.ModsPage.NewProfileName = "Only b"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Assert.False(vm.ModsPage.ProfileChanged);

        vm.ModsPage.SelectedProfile = "Both";
        Assert.All(app.Game.Scan(), m => Assert.True(m.Enabled));
        vm.UndoCommand.Execute(null);
        Assert.False(app.Game.Mod("a").Enabled);
        Assert.Equal("Only b", vm.ModsPage.SelectedProfile);
        Assert.Equal("Only b", app.Open().ModsPage.SelectedProfile);   // remembered
    }

    [Fact]
    public void Apply_profile_reports_missing_mods()
    {
        var dir = app.Game.AddMod("a"); app.Game.AddMod("b");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "One"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[1].Enabled = false;
        vm.ModsPage.NewProfileName = "Two"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Directory.Delete(dir, true);
        vm.ModsPage.SelectedProfile = "One";
        Assert.Contains("Not installed: a", vm.Notice!.Text);
        Assert.True(app.Game.Mod("b").Enabled);
    }

    [Fact]
    public void Refused_profile_switch_keeps_the_old_profile_selected()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "On"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.Visible[0].Enabled = false;
        vm.ModsPage.NewProfileName = "Off"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        app.Isaac.Running = true;
        vm.ModsPage.SelectedProfile = "On";
        Assert.Equal("Off", vm.ModsPage.SelectedProfile);
        Assert.False(app.Game.Mod("a").Enabled);
    }

    [Fact]
    public void Deleted_profile_can_be_undone()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "P"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.DeleteProfileCommand.Execute(null);
        Assert.Empty(vm.ModsPage.Profiles);
        vm.UndoCommand.Execute(null);
        Assert.Equal(["P"], vm.ModsPage.Profiles);
    }

    [Fact]
    public void Many_missing_mods_are_summed_up()
    {
        for (var i = 0; i < 9; i++) app.Game.AddMod($"m{i}");
        var vm = app.Open();
        vm.ModsPage.NewProfileName = "All"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        for (var i = 0; i < 9; i++) Directory.Delete(Path.Combine(app.Game.Paths.ModsDir, $"m{i}"), true);
        vm.ModsPage.NewProfileName = "None"; vm.Refresh(); vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.SelectedProfile = "All";
        Assert.EndsWith("Not installed: m0, m1, m2 and 6 more.", vm.Notice!.Text);
    }

    [Fact]
    public void Damaged_profiles_are_reported()
    {
        Directory.CreateDirectory(app.DataDir);
        File.WriteAllText(Path.Combine(app.DataDir, "profiles.json"), "{ nonsense");
        Assert.Contains("profiles file was damaged", app.Open().Notice!.Text);
    }
}

public sealed class LoadOrderPageTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();
    static string On(MainViewModel vm) => string.Join(" ", vm.ModsPage.On.Select(r => r.Name));
    static string Off(MainViewModel vm) => string.Join(" ", vm.ModsPage.Off.Select(r => r.Name));
    static ModRow Row(MainViewModel vm, string name) => vm.ModsPage.Visible.Single(r => r.Name == name);
    string GameOrder() => string.Join(" ", LoadOrder.Current(app.Game.Scan()).Select(m => m.Folder));
    MainViewModel OpenAbc() { foreach (var f in new[] { "a", "b", "c" }) app.Game.AddMod(f); app.Game.AddMod("x", enabled: false); return app.Open(); }

    [Fact]
    public void Lists_are_split_and_switching_moves_a_mod_across()
    {
        var vm = OpenAbc();
        Assert.Equal(("a b c", "x"), (On(vm), Off(vm)));
        Row(vm, "b").Enabled = false;
        Assert.Equal(("a c", "b x"), (On(vm), Off(vm)));
        Assert.Equal(("On (2)", "Off (2)"), (vm.ModsPage.OnTitle, vm.ModsPage.OffTitle));
        Assert.Equal(["1", "2"], vm.ModsPage.On.Select(r => r.Number));
    }

    [Fact]
    public void New_order_is_written_only_after_review_and_can_be_undone()
    {
        var vm = OpenAbc();
        vm.ModsPage.Drop(Row(vm, "c"), true, Row(vm, "a"));
        Assert.Equal("c a b", On(vm));
        Assert.True(vm.ModsPage.OrderChanged);
        Assert.Equal("a b c x", GameOrder());
        vm.ModsPage.OpenReviewCommand.Execute(null);
        Assert.Equal(new RenameRow("c", "001 c"), vm.ModsPage.Review![0]);
        vm.ModsPage.SaveOrderCommand.Execute(null);
        Assert.Equal("c a b x", GameOrder());
        Assert.False(vm.ModsPage.OrderChanged);
        Assert.False(vm.ModsPage.IsReviewing);
        Assert.Equal("c a b", On(app.Open()));
        vm.UndoCommand.Execute(null);
        Assert.Equal("a b c x", GameOrder());
        Assert.Equal("a", app.Game.Mod("a").Name);
        Assert.False(vm.ModsPage.OrderChanged);
    }

    [Fact]
    public void Discard_keeps_the_games_order()
    {
        var vm = OpenAbc();
        vm.ModsPage.LaterCommand.Execute(Row(vm, "a"));
        Assert.Equal("b a c", On(vm));
        vm.ModsPage.DiscardOrderCommand.Execute(null);
        Assert.Equal("a b c", On(vm));
        Assert.False(vm.ModsPage.OrderChanged);
    }

    [Fact]
    public void Dropping_between_lists_switches_and_places()
    {
        var vm = OpenAbc();
        vm.ModsPage.Drop(Row(vm, "x"), true, Row(vm, "b"));
        Assert.Equal("a x b c", On(vm));
        Assert.True(app.Game.Mod("x").Enabled);
        vm.ModsPage.Drop(Row(vm, "a"), false, null);
        Assert.Equal("x b c", On(vm));
        app.Isaac.Running = true;
        vm.ModsPage.Drop(Row(vm, "a"), true, null);
        Assert.Equal("x b c", On(vm));
    }

    [Fact]
    public void Saving_while_isaac_runs_changes_nothing_and_keeps_the_edit()
    {
        var vm = OpenAbc();
        vm.ModsPage.EarlierCommand.Execute(Row(vm, "b"));
        app.Isaac.Running = true;
        vm.ModsPage.SaveOrderCommand.Execute(null);
        Assert.Equal("a b c x", GameOrder());
        Assert.Equal("b a c", On(vm));
        Assert.Equal("Close Isaac first. Nothing was changed.", vm.Notice!.Text);
    }

    [Fact]
    public async Task Steam_requirements_become_warnings_with_a_fix()
    {
        app.Game.AddMod("a", "Apple", "1"); app.Game.AddMod("lib", "Lib", "2", enabled: false);
        app.Steam.Needs["1"] = [("2", "Lib"), ("3", "[REP] Gone")];
        var vm = app.Open();
        Assert.NotNull(vm.ModsPage.SteamText);
        await vm.ModsPage.CheckSteamCommand.ExecuteAsync(null);
        Assert.Null(vm.ModsPage.SteamText);
        var apple = Row(vm, "Apple");
        Assert.Equal("1 mod is missing something it needs.", vm.Notice!.Text);
        Assert.Equal(["Lib: Off", "Gone: Not installed"], apple.Requirements.Select(r => $"{r.Title}: {r.State}"));
        Assert.True(apple.IsBad);
        vm.ModsPage.FixCommand.Execute(apple.Requirements[1]);
        Assert.Equal("steam://url/CommunityFilePage/3", app.Dialogs.Opened);
        vm.ModsPage.FixCommand.Execute(apple.Requirements[0]);
        Assert.True(app.Game.Mod("lib").Enabled);
        Assert.Equal("Apple", Row(vm, "Lib").NeededByText);
        Row(vm, "Lib").Enabled = false;
        Assert.Equal("Lib is off. Apple needs it.", vm.Notice!.Text);
        vm.ModsPage.SortForMeCommand.Execute(null);
        Row(vm, "Lib").Enabled = true;
        Assert.Equal("Lib Apple", On(vm));
        Assert.Equal("Loads after Lib, which it needs.", apple.PlaceReason);
    }

    [Fact]
    public async Task Steam_being_down_is_explained()
    {
        app.Game.AddMod("a", id: "1"); app.Steam.Down = true;
        var vm = app.Open();
        await vm.ModsPage.CheckSteamCommand.ExecuteAsync(null);
        Assert.Equal("Start Steam first.", vm.Notice!.Text);
        Assert.Equal("Check required mods", vm.ModsPage.CheckText);
    }

    [Fact]
    public void Save_refuses_an_order_that_was_not_reviewed()
    {
        var vm = OpenAbc();
        vm.ModsPage.LaterCommand.Execute(Row(vm, "a"));
        vm.ModsPage.SortForMeCommand.Execute(null);
        vm.ModsPage.OpenReviewCommand.Execute(null);
        Assert.Null(vm.Notice);
        app.Game.AddMod("new"); vm.Refresh();
        vm.ModsPage.SaveOrderCommand.Execute(null);
        Assert.True(vm.ModsPage.IsReviewing);
        Assert.Equal("a b c new x", GameOrder());
        vm.ModsPage.SaveOrderCommand.Execute(null);
        Assert.Equal("b a c x new", GameOrder());
    }

    [Fact]
    public void Overlaps_show_as_notes_and_the_warning_filter_finds_them()
    {
        foreach (var f in new[] { "a", "b" })
        {
            var dir = Directory.CreateDirectory(Path.Combine(app.Game.AddMod(f), "resources")).FullName;
            File.WriteAllText(Path.Combine(dir, "x.png"), f);
        }
        app.Game.AddMod("c");
        var vm = app.Open();
        Assert.Equal("Overlaps b", Row(vm, "a").Line);
        Assert.True(Row(vm, "a").IsOnlyNote);
        vm.ModsPage.OnlyWarnings = true;
        Assert.Equal("a b", On(vm));
        vm.ModsPage.OnlyWarnings = false;
        Row(vm, "b").Enabled = false;
        Assert.Equal(0, vm.ModsPage.WarningCount);
    }

    [Fact]
    public void Lists_can_be_sorted()
    {
        app.Game.AddMod("1", "!Zed"); app.Game.AddMod("2", "Apple");
        var vm = app.Open();
        Assert.Equal("Zed Apple", On(vm));
        vm.ModsPage.SortOn = OnSort.Name;
        Assert.Equal("Apple Zed", On(vm));
        vm.ModsPage.Drop(Row(vm, "Zed"), true, Row(vm, "Apple"));
        Assert.Contains("load order first", vm.Notice!.Text);
        Assert.False(vm.ModsPage.OrderChanged);
    }

    [Fact]
    public void Profile_remembers_its_order()
    {
        var vm = OpenAbc();
        vm.ModsPage.NewProfileName = "First"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.LaterCommand.Execute(Row(vm, "a"));
        Assert.True(vm.ModsPage.ProfileChanged);
        vm.ModsPage.SaveOrderCommand.Execute(null);
        vm.ModsPage.NewProfileName = "Second"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        vm.ModsPage.SelectedProfile = "First";
        Assert.Equal("a b c", On(vm));
        Assert.True(vm.ModsPage.OrderChanged);   // waits for review
        Assert.Equal("b a c x", GameOrder());
    }

    [Fact]
    public void Original_names_can_be_restored_from_backups()
    {
        var vm = OpenAbc();
        Assert.False(vm.BackupsPage.HasNumberedNames);
        vm.ModsPage.LaterCommand.Execute(Row(vm, "a")); vm.ModsPage.SaveOrderCommand.Execute(null);
        Assert.True(vm.BackupsPage.HasNumberedNames);
        vm.BackupsPage.RestoreNamesCommand.Execute(null);
        Assert.Equal("a b c x", string.Join(" ", app.Game.Scan().Select(m => m.Name).Order()));
        Assert.False(vm.ModsPage.OrderChanged);
    }

    [Fact]
    public void Locked_name_list_does_not_stop_the_app()
    {
        var vm = OpenAbc();
        vm.ModsPage.LaterCommand.Execute(Row(vm, "a")); vm.ModsPage.SaveOrderCommand.Execute(null);
        using (File.Open(Path.Combine(app.DataDir, "names.json"), FileMode.Open, FileAccess.Read, FileShare.None)) vm = app.Open();
        vm.Refresh();
        Assert.Equal("b a c", On(vm));
    }
}

public sealed class MainViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public async Task First_run_without_game_asks_for_game_folder()
    {
        app.Installed = false;
        app.Game.AddMod("a");
        var vm = app.Open();
        Assert.True(vm.NeedsGame);
        app.Dialogs.Folder = app.Game.Root;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.True(vm.NeedsGame);
        Assert.Contains("isaac-ng.exe", vm.Notice!.Text);
        app.Dialogs.Folder = app.Game.Paths.GameDir;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.False(vm.NeedsGame);
        Assert.Single(vm.ModsPage.Visible);
        Assert.False(app.Open().NeedsGame);   // remembered
    }

    [Fact]
    public async Task Play_without_launcher_shows_where_to_get_it_and_remembers_a_chosen_one()
    {
        var vm = app.Open();
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Empty(app.Started); Assert.Equal("repentogon", vm.CurrentPage);
        app.Dialogs.File = Path.Combine(app.Game.Root, "REPENTOGONLauncher.exe");
        File.WriteAllText(app.Dialogs.File, "");
        await vm.ChooseLauncherCommand.ExecuteAsync(null);
        await vm.PlayCommand.ExecuteAsync(null);
        await app.Open().PlayCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Started.Count);
    }

    [Fact]
    public async Task Play_backs_up_saves_first_and_still_starts_if_that_fails()
    {
        app.AddSave("11");
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.False(Assert.Single(vm.BackupsPage.Backups).Manual);

        var save = Directory.GetFiles(Path.Combine(app.Game.Paths.SteamDir!, "userdata"), "*", SearchOption.AllDirectories)[0];
        using (File.Open(save, FileMode.Open, FileAccess.Read, FileShare.None)) await vm.PlayCommand.ExecuteAsync(null);
        Assert.Equal(2, app.Started.Count);
        Assert.Contains("could not be backed up", vm.Notice!.Text);
    }

    [Fact]
    public async Task Play_while_running_says_so()
    {
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        app.Isaac.Running = true;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Empty(app.Started);
        Assert.Equal("Isaac is already running.", vm.Notice!.Text);
    }

    [Fact]
    public void Launch_mode_is_remembered()
    {
        app.Open().LaunchMode = LaunchMode.Vanilla;
        Assert.Equal(LaunchMode.Vanilla, app.Open().LaunchMode);
    }

    [Fact]
    public void Mods_added_outside_the_app_appear_after_refresh()
    {
        var vm = app.Open();
        app.Game.AddMod("new");
        vm.Refresh();
        Assert.Single(vm.ModsPage.Visible);
    }

    [Fact]
    public void Locked_log_still_shows_the_mods()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        using var locked = File.Open(Path.Combine(app.Game.Paths.DocsDir, "log.txt"), FileMode.Open, FileAccess.Read, FileShare.None);
        var vm = app.Open();
        Assert.Single(vm.ModsPage.Visible);
        vm.ModsPage.Query = "a";
        Assert.Single(vm.ModsPage.Visible);
        Assert.Equal("The log can't be read right now.", vm.DiagnosePage.Summary);
        Assert.False(vm.DiagnosePage.AllClear);
    }

    [Fact]
    public void Locked_settings_do_not_stop_the_app_and_are_not_overwritten()
    {
        app.Game.AddMod("a");
        app.Open().LaunchMode = LaunchMode.Vanilla;
        var file = Path.Combine(app.DataDir, "settings.json");
        MainViewModel vm;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) vm = app.Open();
        Assert.Contains("settings", vm.Notice!.Text);
        Assert.Single(vm.ModsPage.Visible);
        vm.ModsPage.NewProfileName = "x"; vm.ModsPage.SaveAsNewCommand.Execute(null);
        Assert.Equal(LaunchMode.Vanilla, app.Open().LaunchMode);
    }

    [Fact]
    public async Task Broken_file_picker_does_not_close_the_app()
    {
        app.Installed = false;
        var vm = app.Open();
        app.Dialogs.Fails = true;
        await vm.ChooseGameCommand.ExecuteAsync(null);
        Assert.NotNull(vm.Notice);
    }

    [Fact]
    public async Task Play_warns_when_main_saves_are_missing()
    {
        app.AddRepentogonData();
        var vm = app.Open();
        vm.LaunchMode = LaunchMode.Vanilla;
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Single(app.Started);
        Assert.Contains("main saves were not found", vm.Notice!.Text);
    }
}

public sealed class DiagnoseViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public void Diagnose_never_turns_anything_off_by_itself()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open(); vm.Refresh();
        Assert.Single(vm.DiagnosePage.Findings);
        Assert.True(app.Game.Mod("a").Enabled);
    }

    [Fact]
    public void Turn_off_removes_finding_and_offers_undo()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        vm.DiagnosePage.TurnOffCommand.Execute(vm.DiagnosePage.Findings[0]);
        Assert.Empty(vm.DiagnosePage.Findings);
        Assert.Equal(0, vm.ProblemCount);
        vm.UndoCommand.Execute(null);
        Assert.Single(vm.DiagnosePage.Findings);
    }

    [Fact]
    public void Ignore_lasts_until_a_newer_log()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        vm.DiagnosePage.IgnoreCommand.Execute(vm.DiagnosePage.Findings[0]);
        Assert.Equal(0, vm.ProblemCount);
        Assert.Empty(app.Open().DiagnosePage.Findings);
        app.WriteLog("2027-01-02 12:00:00", "a");
        vm.Refresh();
        Assert.Single(vm.DiagnosePage.Findings);
    }

    [Fact]
    public void New_log_refreshes_findings_after_game_closes()
    {
        app.Game.AddMod("a");
        var vm = app.Open();
        app.Isaac.Running = true; vm.CheckGame();
        Assert.True(vm.IsGameRunning);
        app.WriteLog("2027-01-01 12:00:00", "a");
        app.Isaac.Running = false; vm.CheckGame();
        Assert.Equal(1, vm.ProblemCount);
    }

    [Fact]
    public void No_log_says_play_once_first()
    {
        var page = app.Open().DiagnosePage;
        Assert.Equal("No log yet. Play once, then this page shows what broke.", page.Summary);
    }

    [Fact]
    public void Unknown_finding_has_no_turn_off_button()
    {
        app.WriteLog("2027-01-01 12:00:00", "gone_1");
        var f = Assert.Single(app.Open().DiagnosePage.Findings);
        Assert.False(f.CanTurnOff);
        Assert.Equal("gone_1", f.Title);
    }

    [Fact]
    public async Task Report_contains_no_user_name_or_full_paths()
    {
        app.Game.AddMod("a", "Apple"); app.WriteLog("2027-01-01 12:00:00", "a");
        await app.Open().DiagnosePage.CopyReportCommand.ExecuteAsync(null);
        Assert.Contains("Apple", app.Dialogs.Copied);
        Assert.Contains("mods/a/main.lua:5: boom", app.Dialogs.Copied);
        Assert.DoesNotContain("someone", app.Dialogs.Copied);
        Assert.DoesNotContain(":/", app.Dialogs.Copied);
        Assert.DoesNotContain(@":\", app.Dialogs.Copied);
    }

    [Fact]
    public async Task Busy_clipboard_is_explained()
    {
        app.Game.AddMod("a"); app.WriteLog("2027-01-01 12:00:00", "a");
        var vm = app.Open();
        app.Dialogs.Fails = true;
        await vm.DiagnosePage.CopyReportCommand.ExecuteAsync(null);
        Assert.Equal("The report couldn't be copied. Try again.", vm.Notice!.Text);
    }

    [Theory]
    [InlineData(@"cannot open 'C:\Users\someone'")]
    [InlineData(@"C:\\Users\\someone\\Documents\\x.dat missing")]
    [InlineData("C:/Users//someone/x.dat")]
    [InlineData(@"open \\NAS\someone\x.dat")]
    [InlineData(@"C:\Users\some one\mods\a\main.lua:3: no")]
    public void Report_lines_lose_the_user_name(string line)
    {
        var clean = DiagnoseViewModel.WithoutPaths(line);
        Assert.DoesNotContain("someone", clean);
        Assert.DoesNotContain("some one", clean);
        Assert.DoesNotContain("C:", clean);
    }

    [Fact]
    public void Report_lines_lose_this_users_name_but_keep_the_rest()
    {
        Assert.DoesNotContain(Environment.UserName, DiagnoseViewModel.WithoutPaths($"hello {Environment.UserName}!"));
        Assert.Equal("see https://example.com/help at mods/a/b.lua:5: boom", DiagnoseViewModel.WithoutPaths("see https://example.com/help at D:/Steam Games/mods/a/b.lua:5: boom"));
    }

    [Fact]
    public void Empty_log_is_not_called_fine()
    {
        File.WriteAllText(Path.Combine(app.Game.Paths.DocsDir, "log.txt"), "");
        var page = app.Open().DiagnosePage;
        Assert.False(page.AllClear);
        Assert.Equal("The log is empty. Play once, then this page shows what broke.", page.Summary);
    }
}

public sealed class BackupsViewModelTests : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [Fact]
    public void Back_up_now_adds_a_manual_backup()
    {
        app.AddSave("11");
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.True(Assert.Single(vm.BackupsPage.Backups).Manual);
    }

    [Fact]
    public void Backup_failure_shows_reason_and_lists_nothing_new()
    {
        app.AddSave("11");
        var vm = app.Open();
        app.Isaac.Running = true;
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("Close Isaac first. Nothing was changed.", vm.Notice!.Text);
        Assert.Empty(vm.BackupsPage.Backups);
    }

    [Fact]
    public void Nothing_to_back_up_says_so()
    {
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("No Isaac saves were found.", vm.Notice!.Text);
    }

    [Fact]
    public void Several_steam_accounts_ask_which_one_once()
    {
        app.AddSave("11"); app.AddSave("22");
        var vm = app.Open();
        Assert.True(vm.BackupsPage.NeedsAccount);
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Empty(vm.BackupsPage.Backups);
        vm.BackupsPage.Account = "22";
        Assert.False(vm.BackupsPage.NeedsAccount);
        Assert.Equal("22", app.Open().BackupsPage.Account);
    }

    [Fact]
    public void Backup_without_main_saves_says_so()
    {
        app.AddRepentogonData();
        var vm = app.Open();
        vm.BackupsPage.BackUpNowCommand.Execute(null);
        Assert.Equal("Only REPENTOGON's extra data was backed up. Your main saves were not found.", vm.Notice!.Text);
    }
}
