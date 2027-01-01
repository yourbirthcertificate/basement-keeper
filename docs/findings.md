# Findings

## Checked

- **`repentogon.log` is not used for finding broken mods.** On 1 January 2027 it held only REPENTOGON's own hook and graphics messages and named no mods. `log.txt` named both failures.

## Waiting for the user

P1 vanilla order, P2 file winner, P3 launcher, P4 name overwrite, P5 Steam, P6 Steam Cloud. See Task 1 of plan 1.

## Workshop and launcher (1 January 2027)

- Steam's own library answers Workshop searches, subscribing and required items without an API key. It counts Isaac as running while connected, so a second process (`BasementKeeper.App.exe --steam`) does it and closes after 30 idle seconds and before Play.
- Facepunch.Steamworks 2.3.3 (MIT) doesn't offer required items, so `SteamWorker` calls `steam_api64.dll` directly. The interface names there (`SteamUGC_v014`, `SteamUtils_v009`) belong to that package version. Check them when updating it.
- Valve's SDK agreement (1.1 b) allows handing out the files in `redistributable_bin`, such as `steam_api64.dll`, together with an app. Checked on 1 January 2027.
- The REPENTOGON launcher writes `repentogon_launcher.ini` when it closes, and REPENTOGON writes its `options.ini` too, so neither may be changed while its program runs.
- There is no launcher switch for "repair" alone. `--force-repentogon-update` downloads and installs everything again.
- Steam has no "recently updated" search, so the third sort is "Popular this month".

## Running the launcher hidden (2027-01-01)

- Play passes `--stealth-mode --basement-renovator`. The second one skips the launcher's 3 second countdown and has no other effect in the launcher (v0.5.1-beta source). Worked on a real start.
- The launcher's "Copying Mod files from Steam" window still shows while it checks mods, unless "Don't update mods before playing" is on.
- `launcher.log` is added to, never started anew. Each session begins with `Launcher started, version …`, and times are local. Exit codes can be hex, such as `0xcfffffff`.
- Installing with `--force-repentogon-update` never uses stealth, because that would start Isaac. The app closes the launcher once the log says it is done.
- Isaac deletes `rep+gamestateN.dat` together with REPENTOGON's `*gamestateN.*` files in seven subfolders. A restore brings all of them back. The app ties a run to the mods that were on when it first saw that run.

## Updates and releases (2027-01-01)

- Velopack makes the installer and swaps the files. The `vpk` tool in `release.yml` and the package in the app must have the same version.
- To try an update before publishing, build two versions with `-p:UpdateSource=<folder>` and pack both into that folder with `vpk pack`.
- The installer puts the app in `%LOCALAPPDATA%\BasementKeeper`. Settings and backups are in `%APPDATA%\BasementKeeper`, which it never touches.
