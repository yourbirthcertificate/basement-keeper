# Basement Keeper design

Status: approved on 1 January 2027. "Basement Keeper" is a placeholder name.
Mockup: `mockup/index.html` (throwaway, needs its local server).

## Why

Isaac's built-in mod menu is bad at all four jobs that matter: finding out what broke, ordering mods, switching between sets of mods, and finding or updating them. This app does all four in one window.

It is built for one person first, on a setup with 80 mods, and should be releasable later without a rewrite.

**It has failed if** it damages a save or a mod, makes the user guess which mod broke, or looks great but is slower to use than the in-game menu.

## Decisions made by the user

| Topic | Decision |
|---|---|
| Base | New app, inspired by RimTriage but not a copy |
| Technology | Native Windows desktop app. No Python, no Tauri, no web engine. C# with Avalonia |
| Layout | One page per tool, like RimTriage, with a new look |
| Look | Full Isaac |
| REPENTOGON | Installed, updated and repaired from the app, using the official launcher |
| Workshop | Details, search and subscribe in the app, with Steam as a fallback |
| Load order | Edit mod names, with preview, backup and restore |
| Broken mods | The app suggests, the user decides |
| First release | Everything at once, including crash finder, What changed, Conflicts and save backups |
| Community | Shared rules file, personal overrides, list import and export. Voting later |

## Approaches considered

1. **C# on .NET 10 with Avalonia (chosen).** Draws its own interface with no web engine, handles long lists, has established Steamworks libraries, and leaves Linux possible later. The mockup's styling is rebuilt and RimTriage's logic is rewritten.
2. **Tauri 2 with a web UI.** Closest to the mockup, but depends on WebView2. Rejected by the user.
3. **Python with Qt, forking RimTriage or IsaacMM (both MIT).** Fastest start for the logic. Rejected by the user.

## What we know about the game

Checked on this PC on 1 January 2027:

- Mods live in `<game>/mods/<directory>_<workshop id>`. An empty `disable.it` file turns a mod off.
- Lua mods run in case-sensitive character order of `<name>` in `metadata.xml`. Seen in `log.txt` with REPENTOGON 2.0.0. Not yet checked in vanilla.
- Mod save data is in `<game>/data/<directory>`, so changing `<name>` should not affect it.
- `log.txt` is in `Documents/My Games/Binding of Isaac Repentance+`, along with REPENTOGON's extra save data.
- The live saves, normal and REPENTOGON, are in `<Steam>/userdata/<account>/250900/remote`.
- REPENTOGON runs from `<game>/Repentogon/isaac-ng.exe`, and must be started by its launcher. Launcher settings are in `Documents/My Games/repentogon_launcher.ini`.
- There is no reliable "needs REPENTOGON" field. Many mods mention it in code only as an optional extra.

## Pages

**Mods.** Searchable list with heart switches, a detail note, filters and profiles. A profile stores which mods are on, their order and the launch mode. The Play button and launch mode stay visible on every page.

**Load order.** Drag or use arrow buttons. Every row gives the reason for its position. "Sort for me" only proposes an order. Nothing is written until the rename preview is accepted.

**Workshop.** Search, details, subscribe and unsubscribe. Lists updates and missing mods. If Steam is closed or refuses, every action falls back to opening the Steam page.

**Diagnose.** Reads the last log and shows one entry per failing mod: what happened, the log line, how sure the app is, and Turn off, Reinstall or Ignore. Facts from the log and guesses about the cause are always worded differently. The crash finder is on the same page.

**What changed.** Compares mods, REPENTOGON and the game build with a setup the user marked as working.

**Conflicts.** Mods that are on and replace the same file, grouped by what the player would notice. Known shared libraries, such as the Dead Sea Scrolls menu files, are collapsed.

**Backups.** Saves, original mod names, orders and profiles.

**REPENTOGON.** Version, unstable updates setting, mods that need it, and install, repair or update through the launcher.

## Rules that matter

**Writing files**
- Refuse every write while `isaac-ng.exe` is running.
- Order: show the change, back up, write to a temporary file, replace, read back and check.
- Keep the original `<name>` the first time a mod is seen. Change only that element and leave the rest of the file byte for byte the same.
- A batch that fails halfway is rolled back. If the app was closed mid-batch, it offers to finish or undo on the next start.
- Backups live in the app's own data folder, never in the game folder. Original names are kept forever. For saves, keep the newest 20 automatic backups and all manual ones.

**Ordering**
- Write a fixed-width number before the cleaned name, such as `001 Custom Stage API`. Number all installed mods, so turning one on needs no renaming.
- If a Workshop update restores an original name, flag it and offer to reapply. Never reapply silently.
- If an update brings a name the app didn't write, save it as that mod's new original name.
- Switching to a profile with a different order shows the same rename preview. Profiles that only differ in which mods are on switch at once.
- Rule strength: dependencies, then the user's rules, then the shared rules, then the author's own position. Mods with no rule keep their current relative order.
- If rules form a loop, drop the weakest and show which one was dropped.

**Shared rules**
- A YAML file in a public GitHub repository, changed by pull request. Starts from IsaacMM's MIT-licensed `masterlist.yaml`, with its licence notice and credit.
- Mods are matched by Workshop ID first, and by name only for local mods.
- The app downloads rules only when asked, checks them before use, and keeps the last good copy. Rules are data and can never run code.

**Broken mods**
- **Certain:** the log names a file inside the mod's folder. **Likely:** it gives only a mod name. **Unknown:** neither, so suggest the crash finder.
- Repeated errors become one entry with a count.
- Reinstall keeps the mod's save data, backs up its folder, then asks Steam for a fresh copy. Local mods have no Reinstall button.
- Read both the normal log and `repentogon.log`.

**Crash finder**
- Save the full setup before the first round and restore it on finish, stop or after an app crash.
- Keep required libraries on with the mods that need them.
- Confirm the result with one run without the suspect and one with only the suspect and its requirements. If those disagree, say that several mods may be involved.

**REPENTOGON label**
- "Needs it" only when the mod's name has an RGON tag, its author states it, or a shared rule says so. "Uses it if present" when only the code mentions it.

**Saves**
- Back up both the normal and REPENTOGON saves before a restore. Explain the Steam Cloud risk first.
- Never edit the contents of a save.

**Privacy**
- No account, no tracking. Requests go only to Steam and GitHub. Reports leave out the Windows user name and folder paths.

## Look

- The sidebar is a floor of connected rooms, after the in-game map. Pages are stained paper on a basement wall. Hearts are switches.
- Hand-drawn edges go on frames, headings and icons only. Mod names, errors and controls use Atkinson Hyperlegible. Headings use Londrina Solid. Both are open fonts and ship inside the app.
- All art is original. No sprites, fonts, music or logos from the game. Mod thumbnails are loaded from the user's own mods or Steam and are never bundled.
- Everything works by keyboard. On and off is written in text as well as shown by colour. Reduced motion is respected. Minimum window is 1024 by 700.
- A list of 1,000 mods must scroll smoothly.

## Structure

Two C# projects plus tests. `Core` owns every file, process and Steam call and knows nothing about the UI. `App` is the Avalonia interface and only calls `Core`.

| Part | Job |
|---|---|
| `locate` | Find Steam, the game, saves and the launcher |
| `mods` | Scan, turn on or off, read and write names |
| `order` | Rules and sorting, with no file access |
| `logs` | Turn a log into findings, with no file access |
| `conflicts` | Find files replaced by more than one mod |
| `snapshot` | Setup comparison, profiles and backups |
| `bisect` | Crash finder rounds, with no file access |
| `workshop` | Steam search, details and subscriptions |
| `rgon` | Version, settings and launcher control |

## Questions to test first

Each is a small throwaway test, run on copied files where possible. The answer can change the design.

| Question | If the answer is no |
|---|---|
| Does vanilla use the same name order? | Handle each launch mode separately |
| Which mod wins when two replace the same file? | Show conflicts without naming a winner |
| Can the app search and subscribe through Steam, and does Steam show Isaac as running? | Use public details plus Steam links |
| Can the launcher be started for play, install and repair without extra clicks? | Open the launcher and explain the next step |
| When do updates overwrite `<name>`, and does the launcher do it just before play? | Check order after updates, warn before Play |
| Does Steam Cloud replace a restored save? | Guide the user to pause Cloud for Isaac first |

## Build order

One release, built in stages that each work and are tested:

1. The tests above
2. Finding the game, scanning, on and off, profiles, backups, Play
3. Log reader and Diagnose
4. Load order and shared rules
5. What changed, Conflicts, crash finder
6. REPENTOGON and Workshop
7. Full styling pass, installer, and a check on the real setup

## Testing

- Automated tests use a made-up game folder, never the real one. They cover unusual names, broken XML, a write that fails halfway, rule loops and real log lines with personal paths removed.
- The real mods folder is written to only after a full backup and the user's go-ahead.
- Finished means: sorting then restoring returns every `metadata.xml` to its original bytes, and the 1 January log reports IPECAC and POG for Good Items.

## Not in the first release

Voting, accounts, Linux or Mac, editing mods or saves, replacing the REPENTOGON launcher, and fixing broken mod code.

## Calls I made

App name, fonts, numbering all mods, 20 automatic save backups, 1024 by 700 minimum, and the strength order of the rules.
