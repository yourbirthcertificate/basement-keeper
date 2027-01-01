# Basement Keeper Plan 1: Foundation and Diagnose

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A working Windows app that lists Isaac mods, turns them on and off, saves profiles, backs up saves, starts the game, and names the mods that broke in the last run.

**Architecture:** `Core` is a class library that owns all file, process and Steam access and has no UI references. `App` is the Avalonia interface and reaches the system only through `Core`. Tests run against made-up folders, never the real game.

**Tech Stack:** .NET 10, Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2, xunit.v3 3.2.2, Avalonia.Headless.XUnit 12.2.2

**Spec:** `docs/2027-01-01-basement-keeper-design.md`

## Roadmap

One public release, built through four plans. Later plans are written after Task 1, because its answers can change them.

| Plan | Contents | Waits for |
|---|---|---|
| **1 (this one)** | Tests of unknowns, mod list, profiles, save backups, Play, Diagnose | Nothing |
| 2 | Load order, shared rules, name backup and restore, import and export | P1, P4 |
| 3 | Conflicts, What changed, crash finder | P2, Plan 2 |
| 4 | Workshop, REPENTOGON install and repair, save restore, final styling, installer | P3, P5, P6 |

Pages from later plans do not appear in the sidebar until they work.

## Global Constraints

- Native Windows desktop app. No Python, no Tauri, no WebView or other web engine.
- `net10.0`, nullable enabled, warnings are errors. xunit.v3 stays below 4.0.0, because Avalonia.Headless.XUnit 12.2.2 requires it.
- Refuse every write while a process named `isaac-ng` is running.
- Writes go to a temporary file, then replace, then are read back.
- App data goes in `%APPDATA%/BasementKeeper`, never in the game folder.
- Automated tests never touch the real game, saves or Steam folders.
- No mod is turned off because of an error unless the user chooses it.
- Facts from the log and guesses about the cause are worded differently.
- Original art only. Atkinson Hyperlegible for mod names, errors and controls. Londrina Solid for headings. Both ship in the app with their licence files.
- Everything works by keyboard. On and off is also written as text. Minimum window 1024 by 700.
- No tracking. This plan makes no network requests.
- Interface text is sentence case and plain English, matching the mockup.

## Review Focus

1. A mod with broken or missing `metadata.xml` still appears, under its folder name, and can be turned off. (Task 2)
2. Isaac starts between opening the app and clicking a heart: nothing is written and the app says why. (Task 3)
3. A profile names a mod that has since been removed: the rest applies and the missing mod is listed. (Task 4)
4. The log is missing, empty, or still being written by the game: no crash, and a clear message. (Task 6)
5. Steam is on another drive, or has several libraries or accounts: the right folder is found, or the user is asked. (Tasks 2 and 5)

## Files

```
src/BasementKeeper.Core/
  GameLocator.cs  ModScanner.cs  WriteGuard.cs  SafeFile.cs  ModToggler.cs
  ProfileStore.cs  SaveBackups.cs  LogReader.cs  GameLauncher.cs  Settings.cs
src/BasementKeeper.App/
  App.axaml  MainWindow.axaml  Theme/  Controls/  Assets/
  Pages/{Mods,Diagnose,Backups}Page.axaml   ViewModels/
tests/BasementKeeper.Core.Tests/    FakeGame.cs, Fixtures/, one test file per Core file
tests/BasementKeeper.App.Tests/     headless UI tests
docs/findings.md
```

---

### Task 1: Answer the unknowns

Throwaway checks. Each needs the user present, because they start Isaac or change Steam settings. Ask before each one, back up first, and undo it afterwards.

**Files:** Create `docs/findings.md`

- [ ] **P1, vanilla order.** Start vanilla once. Compare the `Running Lua Script:` lines in `log.txt` with a case-sensitive sort of `<name>`.
- [ ] **P2, file winner.** Make two local test mods, `zz_probe_a` and `zz_probe_b`, that replace the same harmless menu image with different solid colours. Start Isaac, note the colour, swap their names, repeat. Delete both mods.
- [ ] **P3, launcher.** Find out whether `REPENTOGONLauncher.exe --isaac="<path to isaac-ng.exe>"` starts the game with no clicks, and whether any argument installs or repairs. Record where the launcher can be found reliably.
- [ ] **P4, name overwrite.** Back up one Workshop mod's `metadata.xml`, put `001 ` before its name, then start once with each launch mode. Record whether and when the name is reset. Restore the file.
- [ ] **P5, Steam.** In a throwaway console program using Facepunch.Steamworks 2.3.3 with app ID 250900, search the Workshop and read one item. With the user's go-ahead, subscribe to one small mod and unsubscribe. Record whether Steam shows Isaac as running and whether it blocks Play.
- [ ] **P6, Steam Cloud.** With save files backed up in two places, use the emptiest save slot to check whether an older restored file is replaced on the next start. Put the original back.
- [ ] Write each question, what was done, the result and the effect on Plans 2 to 4 in `docs/findings.md`. Commit.

Tasks 2 to 6 do not depend on these answers. Task 7 uses P3.

---

### Task 2: Find the game and list mods

**Files:** Create the solution, both projects, both test projects, `GameLocator.cs`, `ModScanner.cs`, `FakeGame.cs` and their tests.

**Interfaces, produces:**

```csharp
public sealed record GamePaths(string GameDir, string ModsDir, string DocsDir, string? SteamDir);
public sealed record Mod(string Folder, string FullPath, string Name, string DisplayName,
    string? WorkshopId, string Version, string Description, IReadOnlyList<string> Tags,
    bool Enabled, bool HasLua, string? ThumbnailPath, string? Problem);

public static class GameLocator {
    public static IReadOnlyList<string> ParseLibraries(string vdfText);
    public static GamePaths? Find(string? steamDir, string documentsDir);
    public static GamePaths? FromGameDir(string gameDir, string? steamDir, string documentsDir);
}
public static class ModScanner {
    public static IReadOnlyList<Mod> Scan(string modsDir);
    public static string CleanName(string name);
}
// Tests: FakeGame : IDisposable, with Paths and AddMod(folder, name, id, enabled, lua, rawXml)
```

- [ ] **Step 1: Write failing tests**

```csharp
ParseLibraries_reads_every_path      // "C:\\Steam" and "E:\\SteamLibrary" -> both, unescaped
Find_uses_library_that_has_manifest  // appmanifest_250900.acf only in the second library
Find_returns_null_when_not_installed
Scan_reads_name_id_version_tags      // tags come from <tag id="..."/>
Scan_disable_it_means_off
Scan_keeps_mod_with_broken_xml       // Name == Folder, Problem != null
Scan_keeps_mod_without_metadata      // Name == Folder, Problem != null
Scan_sorts_by_DisplayName_ignoring_case

[Theory]
[InlineData("!!~External item descriptions", "External item descriptions")]
[InlineData(" Custom Stage API", "Custom Stage API")]
[InlineData("'Enhanced Boss Bars", "Enhanced Boss Bars")]
[InlineData("[RGON] Repentance Plus!", "Repentance Plus!")]
[InlineData("Lazy MattPack [RGON]", "Lazy MattPack [RGON]")]
[InlineData("!!!", "!!!")]           // never clean a name to nothing
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement. `DocsDir` is `My Games/Binding of Isaac Repentance+` under the documents folder. `Name` keeps leading spaces, because they affect order. A thumbnail is the first `.png`, `.jpg` or `.gif` with `thumb`, `preview` or `icon` in its name.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `find the game and list mods`.

---

### Task 3: Turn mods on and off safely

**Files:** Create `WriteGuard.cs`, `SafeFile.cs`, `ModToggler.cs` and tests.

**Interfaces**
- Consumes: `Mod`, `FakeGame`
- Produces:

```csharp
public interface IGameProcess { bool IsRunning(); }        // real one checks "isaac-ng"
public sealed class GameRunningException : Exception;
public sealed class WriteGuard(IGameProcess game) { public void ThrowIfRunning(); }
public static class SafeFile { public static void WriteAllText(string path, string text); }
public sealed class ModToggler(WriteGuard guard) {
    public void Set(Mod mod, bool enabled);
    public void SetMany(IReadOnlyDictionary<Mod, bool> changes);   // all or nothing
}
```

- [ ] **Step 1: Write failing tests**

```csharp
Set_off_creates_empty_disable_it
Set_on_deletes_disable_it
Set_same_state_changes_nothing
Set_throws_and_writes_nothing_while_game_runs
SetMany_undoes_earlier_changes_when_one_fails   // one mod folder deleted before the call
SafeFile_keeps_old_content_when_replace_fails   // target held open without sharing
SafeFile_leaves_no_temp_file_behind
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement. Check the guard immediately before each change, not only once per batch.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `turn mods on and off safely`.

---

### Task 4: Profiles and settings

**Files:** Create `ProfileStore.cs`, `Settings.cs` and tests.

**Interfaces**
- Consumes: `Mod`, `ModToggler`, `SafeFile`
- Produces:

```csharp
public enum LaunchMode { Repentogon, Vanilla }
public sealed record Profile(string Name, IReadOnlyList<string> EnabledFolders,
    IReadOnlyList<string> Order, LaunchMode Mode);        // Order is stored now, used in Plan 2
public sealed record ApplyResult(int TurnedOn, int TurnedOff, IReadOnlyList<string> Missing);
public sealed class ProfileStore(string dataDir, ModToggler toggler) {
    public IReadOnlyList<Profile> All();
    public void Save(Profile profile);
    public void Delete(string name);
    public ApplyResult Apply(Profile profile, IReadOnlyList<Mod> installed);
}
public sealed record Settings(string? GameDir, string? LauncherPath, LaunchMode Mode,
    string? LastProfile, string? SteamAccountId);
public sealed class SettingsStore(string dataDir) { public Settings Load(); public void Save(Settings s); }
```

- [ ] **Step 1: Write failing tests**

```csharp
Save_then_All_returns_same_profile
Save_same_name_replaces_ignoring_case
Profile_names_may_contain_slashes_and_emoji   // "Co-op / night 💀" survives a round trip
Apply_turns_listed_on_and_others_off
Apply_lists_missing_mods_and_applies_the_rest
Apply_throws_while_game_runs_and_changes_nothing
Load_with_damaged_file_returns_defaults_and_keeps_a_copy   // renamed to *.damaged
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement with `System.Text.Json`. Keep all profiles in one `profiles.json`, so names never become file names.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `add profiles and settings`.

---

### Task 5: Back up saves

Backup only. Restoring waits for P6 and Plan 4.

**Files:** Create `SaveBackups.cs` and tests.

**Interfaces**
- Consumes: `GamePaths`, `WriteGuard`
- Produces:

```csharp
public sealed record SaveBackup(string Path, DateTimeOffset When, bool Manual, int FileCount);
public sealed class SaveBackups(string dataDir, WriteGuard guard, TimeProvider clock) {
    public IReadOnlyList<string> FindSaveFolders(GamePaths paths);
    public SaveBackup? Create(GamePaths paths, string accountId, bool manual);   // null: no saves
    public IReadOnlyList<SaveBackup> All();        // newest first
}
```

Save files are:
- `<Steam>/userdata/<account>/250900/remote/*`, which holds the live saves, including `rep+...` and `rgon_steam_...`
- `<DocsDir>/Repentogon/**`

- [ ] **Step 1: Write failing tests**

```csharp
FindSaveFolders_lists_each_steam_account
Create_copies_cloud_and_repentogon_files
Create_verifies_copy_by_hash          // changed copy -> exception, and no backup is listed
Create_with_no_saves_returns_null
Automatic_backups_keep_newest_20
Manual_backups_are_never_removed
Create_never_changes_source_files
Create_refuses_while_game_runs
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement. Each backup is one zip with a manifest of paths and SHA-256 hashes. Write it under a temporary name and rename it once verified. Refuse while Isaac runs, because saves may be half written.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `back up saves`.

---

### Task 6: Read the log

**Files:** Create `LogReader.cs`, `Fixtures/log-2027-01-01.txt` and tests. The fixture is a trimmed copy of the real log with the Windows user name removed.

**Interfaces**
- Consumes: `Mod`
- Produces:

```csharp
public enum Sureness { Certain, Likely, Unknown }
public enum FailureKind { DidNotLoad, KeptFailing }
public sealed record Finding(Mod? Mod, string? ReportedName, FailureKind Kind,
    Sureness Sureness, int Count, string SampleLine);
public sealed record LogReport(DateTimeOffset? Started, string? GameVersion,
    bool Repentogon, IReadOnlyList<Finding> Findings);
public static class LogReader {
    public static LogReport? Read(string logPath, IReadOnlyList<Mod> mods);   // null: no log yet
    public static LogReport Parse(TextReader log, IReadOnlyList<Mod> mods);
}
```

Line shapes to recognise:

```
[INFO] - Logging started at [2027-01-01 12:48:01 GMT]
[INFO] - Binding of Isaac: Repentance+ v1.9.7.12.J273
[INFO] - ERR: <path>/mods/<folder>/classy.lua:12: assertion failed!
[INFO] - There was an error running the lua file: <path>/mods/<folder>/main.lua
[INFO] - Lua Debug: Error in "MC_USE_ITEM" call from "Poglite": <path>/mods/<folder>/main.lua:540: <message>
```

- [ ] **Step 1: Write failing tests**

```csharp
Real_log_names_ipecac_and_pog
  // exactly 2 findings
  // ipecac_1925867065:         DidNotLoad,  Certain
  // pogforgooditems_2490515687: KeptFailing, Certain
Repeated_errors_become_one_finding_with_count   // 3 lines -> Count 3
ERR_line_is_sample_for_the_load_failure         // the ERR line, not "There was an error running"
Name_without_path_is_Likely_when_one_mod_matches
Name_without_path_is_Unknown_when_none_match
Folder_match_ignores_case_and_slash_direction
Gmt_start_time_is_read_as_utc
Missing_log_returns_null
Empty_log_returns_no_findings
Log_being_written_can_still_be_read             // another handle holds it open for writing
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement, reading one line at a time with `FileShare.ReadWrite | FileShare.Delete`. `Repentogon` is true when the command line in the log runs from a `Repentogon` folder. Before adding `repentogon.log`, check whether it names failing mods. If it only repeats `log.txt`, record that in `docs/findings.md` and leave it out.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Read the real log without changing it. Expected: IPECAC once, and POG for Good Items with 1,685 errors, unless Isaac has run since 1 January. Commit as `name broken mods from the log`.

---

### Task 7: Start the game

**Files:** Create `GameLauncher.cs` and tests.

**Interfaces**
- Consumes: `GamePaths`, `Settings`, `IGameProcess`, result of P3
- Produces:

```csharp
public sealed record LaunchPlan(string FileName, IReadOnlyList<string> Arguments, string? Problem);
public static class GameLauncher {
    public static LaunchPlan Plan(GamePaths paths, LaunchMode mode, string? launcherPath);
    public static void Start(LaunchPlan plan, IGameProcess game);
}
```

- [ ] **Step 1: Write failing tests**

```csharp
Vanilla_opens_steam_rungameid_250900       // "steam://rungameid/250900"
Repentogon_starts_launcher_with_game_path  // the exact argument confirmed by P3
Repentogon_without_launcher_has_Problem    // "Choose where REPENTOGONLauncher.exe is."
Start_refuses_when_game_is_already_running
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement. If P3 found that the launcher needs a click, open it and have the app say so. Never start `Repentogon/isaac-ng.exe` directly.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `start the game`.

---

### Task 8: Window, theme and Mods page

**Files:** Create the App project files, `Theme/`, `Controls/{RoomNav,PaperPanel,HeartSwitch}`, `Pages/ModsPage.axaml`, `ViewModels/{MainViewModel,ModsViewModel}.cs` and tests.

**Interfaces**
- Consumes: everything in Tasks 2 to 7
- Produces:

```csharp
public partial class MainViewModel    // CurrentPage, ProblemCount, LaunchMode, PlayCommand, Notice, Refresh()
public partial class ModsViewModel    // Query, Filter, Visible, Selected, ToggleCommand, Profiles,
                                      // ApplyProfileCommand, SaveProfileCommand
public enum ModFilter { All, On, Off, Broken }
public sealed record Notice(string Text, Action? Undo);
```

Colours from the mockup: wall `#4a352b`, paper `#cdb78f`, lit paper `#dccaa6`, ink `#25160f`, blood `#8e1616`, soul `#2c546e`, moss `#3f5a1f`.

- [ ] **Step 1: Write failing tests**

```csharp
Search_matches_name_and_tags
Broken_filter_shows_only_mods_with_findings
Toggle_updates_file_and_offers_undo
Toggle_while_game_runs_keeps_state_and_shows_notice   // "Close Isaac first. Nothing was changed."
Apply_profile_reports_missing_mods
Heart_switch_toggles_with_space_and_exposes_toggle_state
First_run_without_game_asks_for_game_folder
Play_without_launcher_asks_where_it_is_and_remembers
Thousand_mods_create_fewer_than_60_row_controls       // proves the list is virtualised
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement to match the mockup's Mods page. Draw frames, rooms and hearts as original vector art. Text and mod rows get no distortion. Load thumbnails in the background, decoded at 160 pixels at most, with the first letter as a fallback. Leave out the "Needs REPENTOGON" filter until shared rules exist in Plan 2.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Run the app against a `FakeGame` folder at 1280 by 800 and 1024 by 700. Compare screenshots with the mockup, and go through the page with the keyboard only. Commit as `add window and mods page`.

---

### Task 9: Diagnose and Backups pages

**Files:** Create `Pages/{DiagnosePage,BackupsPage}.axaml`, `ViewModels/{DiagnoseViewModel,BackupsViewModel}.cs` and tests.

**Interfaces**
- Consumes: `LogReader`, `ModToggler`, `SaveBackups`, `MainViewModel`
- Produces: `DiagnoseViewModel` with `Findings`, `TurnOffCommand`, `IgnoreCommand`, `CopyReportCommand`. `BackupsViewModel` with `Backups`, `BackUpNowCommand`.

- [ ] **Step 1: Write failing tests**

```csharp
Diagnose_never_turns_anything_off_by_itself
Turn_off_removes_finding_and_offers_undo
Ignore_lasts_until_a_newer_log                // keyed on LogReport.Started
New_log_refreshes_findings_after_game_closes
No_log_says_play_once_first
Unknown_finding_has_no_turn_off_button
Report_contains_no_user_name_or_full_paths
Backup_failure_shows_reason_and_lists_nothing_new
Several_steam_accounts_ask_which_one_once     // stored in Settings.SteamAccountId
```

- [ ] **Step 2:** Run `dotnet test`. Expected: the new tests fail.
- [ ] **Step 3:** Implement to match the mockup, without the Reinstall button and crash finder, which come in later plans. Backups has no Restore button yet, and explains where the backup files are.
- [ ] **Step 4:** Run `dotnet test`. Expected: all pass.
- [ ] **Step 5:** Commit as `add diagnose and backups pages`.

---

### Task 10: Check it on the real setup

- [ ] Publish with `dotnet publish src/BasementKeeper.App -c Release -r win-x64 --self-contained`. Start the result from another folder.
- [ ] **Reading only:** confirm it shows the same number of mods, on and off, as the folders on disk, and the findings from Task 6.
- [ ] Ask the user before the first write. Make a save backup and a copy of every `metadata.xml` and the list of `disable.it` files.
- [ ] Turn one harmless mod off and on. Save a profile, apply it, and confirm the on and off list matches the copy.
- [ ] Start Isaac from the app in both launch modes. Confirm that hearts are refused while it runs and Diagnose refreshes after it closes.
- [ ] Record results in `docs/findings.md`, fix what failed, and commit. Then write Plan 2.
