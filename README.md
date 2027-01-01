<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo-dark.png">
    <img alt="Basement Keeper: mods, load order and saves for Isaac" src="assets/logo-light.png" width="640">
  </picture>
</p>

Basement Keeper is a mod manager for The Binding of Isaac: Repentance+ on Windows. It sorts your mods, tells you which one broke your last run, and looks after your saves. It works with and without REPENTOGON.

![The Mods page](docs/screenshots/mods.png)

*The screenshots show made-up mods.*

## Download

Get **BasementKeeper-win-Setup.exe** from the [latest release](https://github.com/yourbirthcertificate/basement-keeper/releases/latest). If you don't want to install anything, take **BasementKeeper-win-Portable.zip** and unpack it somewhere.

You need Windows 10 or 11 (64-bit), and Isaac on Steam.

The installer isn't signed, because a certificate costs money. Windows may warn you about an unknown publisher. Choose "More info", then "Run anyway" if you trust it. Everything in it is built from this repository by [GitHub Actions](.github/workflows/release.yml).

The app looks for a new version when it opens and tells you about it. It only downloads one when you click, and you can turn the check off in Settings.

## What it does

**Mods and load order.** Switch mods with one click and save sets as profiles. "Sort for me" uses community rules and shows you the new order before it saves anything. You can also drag mods yourself.

**Finding what broke.** Diagnose reads Isaac's log and names the mods with errors. If the log doesn't help, the crash finder turns off half your mods at a time until one is left. Nothing stays off unless you say so.

![The Diagnose page](docs/screenshots/diagnose.png)

**Steam Workshop.** Search and subscribe without leaving the app. It can also check whether your mods have the other mods they need.

**REPENTOGON.** Play starts Isaac through the official launcher, which stays in the background. Its options are in the app too. The launcher is made by the [REPENTOGON team](https://github.com/TeamREPENTOGON/Launcher). It isn't part of this download, and the app fetches it for you if you ask.

**Saves.** Your saves are copied before every start, and you can put a copy back. If you have an unfinished run and your mods have changed since, the app warns you first, because Isaac can delete a run it can't load.

![The warning about an unfinished run](docs/screenshots/run-warning.png)

## Good to know

- This is an early version, built around one setup with 80 mods. Starting Isaac through REPENTOGON, subscribing and reinstalling a mod have been tried on a real game. Installing REPENTOGON from the app and restoring saves have only been tested on a made-up one.
- Isaac loads mods by name. To change the order, the app puts numbers in front of the names in each mod's `metadata.xml`. "Restore original names" on the Backups page takes them out again.
- Steam counts Isaac as running while you use the Workshop page. That ends about 30 seconds after you stop.
- Your settings and backups are in `%APPDATA%\BasementKeeper`. Uninstalling leaves them there.
- The app talks to Steam and GitHub, and to nobody else. It collects nothing about you.

Found a bug? [Open an issue](https://github.com/yourbirthcertificate/basement-keeper/issues) and say what you did and what happened. Isaac's log has your Windows user name in it, so take that out before you post it.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet run --project src/BasementKeeper.App
dotnet test
```

To publish a version, describe it in `CHANGELOG.md` and push a tag such as `v0.3.1`. GitHub builds the installer and the release.

## Licence and credits

The code is under the [MIT licence](LICENSE). The load order rules come from [IsaacMM](https://github.com/PetricaT/IsaacMM). Other libraries and fonts are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

This is a fan project. It isn't made or approved by Nicalis, Edmund McMillen, Valve or the REPENTOGON team. All art in the app was drawn for it, and nothing was taken from the game.
