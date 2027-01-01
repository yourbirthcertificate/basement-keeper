<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo-dark.png">
    <img alt="Basement Keeper: mods, load order and saves for Isaac" src="assets/logo-light.png" width="640">
  </picture>
</p>

Isaac has enough problems down there without your mods adding to them.

Basement Keeper is a mod manager for The Binding of Isaac: Repentance+ on Windows. It sorts your load order and names the mods that broke in your last run. It also backs up your saves before you go down, with or without REPENTOGON.

![The Mods page](docs/screenshots/mods.png)

*The mods in these screenshots are made up.*

## Download

Get **BasementKeeper-win-Setup.exe** from the [latest release](https://github.com/yourbirthcertificate/basement-keeper/releases/latest). If you don't want to install anything, take **BasementKeeper-win-Portable.zip** and unpack it somewhere.

You need Windows 10 or 11 (64-bit), and Isaac on Steam.

The installer isn't signed, because a certificate costs money. Windows may warn you about an unknown publisher. Choose "More info", then "Run anyway" if you trust it. Everything in it is built from this repository by [GitHub Actions](.github/workflows/release.yml).

When the app opens, it checks for a new version and tells you if there is one. It only downloads it when you click. You can turn the check off in Settings.

## What's in the basement

Turn mods on and off with one click, and save a set of them as a profile. "Sort for me" uses community rules and shows you the new order before it saves anything. You can also drag mods yourself.

The Diagnose page reads Isaac's log and names the mods with errors. If the log is no help, the crash finder turns off half your mods, you play, and you say if it broke again. It keeps halving until one suspect is left. Nothing stays off unless you say so.

![The Diagnose page](docs/screenshots/diagnose.png)

You can search the Steam Workshop and subscribe inside the app. It can also check whether your mods have the other mods they need.

![The Workshop page, with mods that should not exist](docs/screenshots/workshop.png)

*None of these are real. Please don't make the 2-ply one.*

If you use REPENTOGON, Play starts Isaac through its official launcher, which stays in the background. The launcher's options are in the app too. The launcher is made by the [REPENTOGON team](https://github.com/TeamREPENTOGON/Launcher). It isn't part of this download, but the app can fetch it for you.

Every time you press Play, the app copies your saves. Treat the copies as extra lives and put one back when something eats your progress. If you have an unfinished run and your mods have changed since, the app warns you first, because Isaac can delete a run it can't load.

![The warning about an unfinished run](docs/screenshots/run-warning.png)

## Before you jump down the trapdoor

- This is an early version, built around one setup with 80 mods. Starting Isaac through REPENTOGON, subscribing and reinstalling a mod have been tried on a real game. Installing REPENTOGON from the app and restoring saves have only been tested on a made-up one.
- Isaac loads mods by name. To change the order, the app puts numbers in front of the names in each mod's `metadata.xml`. "Restore original names" on the Backups page takes them out again.
- Steam counts Isaac as running while you use the Workshop page. That ends about 30 seconds after you stop.
- Your settings and backups are in `%APPDATA%\BasementKeeper`. Uninstalling leaves them there.
- The app only connects to Steam and GitHub, and it collects nothing about you.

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

This is a fan project. It isn't made or approved by Nicalis, Edmund McMillen, Valve or the REPENTOGON team. All art in the app was drawn for it, and nothing was taken from the game. The joke mods in the Workshop picture are edited from my own Isaac screenshots, and the MIT licence doesn't cover those ([details](docs/demo-mods/README.txt)).
