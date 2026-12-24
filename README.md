# Kreaton Packages

[![Release](https://img.shields.io/github/v/release/kreaton/KreatonPackages)](https://github.com/kreaton/KreatonPackages/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
![WPF](https://img.shields.io/badge/UI-WPF-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/KreatonPackages?style=flat&logo=github&color=yellow)](https://github.com/kreaton/KreatonPackages/stargazers)

⭐ If Kreaton Packages earns a place on your machine, [star it on GitHub](https://github.com/kreaton/KreatonPackages) — it's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/KreatonPackages/releases/latest/download/KreatonPackages-win-Setup.exe)** · [How to install](#install)

![Kreaton Packages: every app as a card, with buttons to install, launch and uninstall](images/screenshot.png)

**A small personal store for Kreaton's Windows apps.**

Every free Windows app from [kreaton](https://github.com/kreaton) in one window, with the icons, names and descriptions from [the store page](https://kreaton.github.io/WindowsApps/). Install, update, launch and uninstall each one with a click, see which have new releases, and update them all at once. There is nothing to pay for and no account.

## Install

**[Download the installer](https://github.com/kreaton/KreatonPackages/releases/latest/download/KreatonPackages-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it.

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts, downloads it in the background and installs it when you close the app.

The apps you install from inside Kreaton Packages don't get those warnings: the app downloads them itself, so they never pass through the browser. If you remove Kreaton Packages, the apps you installed with it stay installed.

## What it does

- One compact card per app: icon, name, tagline, description, tags and the app's colour, read from the store page and cached with its icons, so it also works offline
- Each card shows the **latest release**, with its version, date and age, and **Beta** for apps that only have pre-releases yet
- **Install** or **Update**, **Launch** and **Uninstall** on every card, as ordinary Windows buttons; **Update all** updates everything that has a new version
- Filter to **All**, **Installed**, **Updates**, **Not installed** or **Beta**, each with a count
- **Released**: only apps whose latest release is from the last 7 days, 30 days, 3 months or year, or older than a year
- Click a tag on a card to show only apps with that tag
- Search names, taglines, descriptions and tags
- **Sort by** the store page's order, name, newest or oldest release, or updates first; the order is remembered
- Links to each app's video and GitHub page
- Light or dark, following Windows

## Keyboard shortcuts

| Key | Action |
| --- | --- |
| Ctrl+F | Search |
| Esc | Clear the search |
| F5 | Refresh: fetch the list again |
| F1 | About |

## Good to know

- Apps are downloaded by Kreaton Packages itself, over HTTPS from their GitHub release, checked against GitHub's SHA-256 digest and run directly. Nothing goes through the browser, so there's no "Keep anyway" step and no SmartScreen prompt on the downloaded installer.
- No other tools are needed (no winget, PowerShell, gh or vpk). Each app is installed with its own installer:

  | Release file | Install and update | Uninstall |
  |---|---|---|
  | `*-Setup.exe` (Velopack) | `Setup.exe --silent`, for your user only, no admin | `Update.exe uninstall --silent` |
  | `*.msi` | `msiexec /i /qn` (Windows asks for admin) | `msiexec /x /qn` |
  | other `*Setup*.exe` | runs the installer with its own window | the uninstall command it registered |
  | portable `*.zip` | unpacked into `%LOCALAPPDATA%\KreatonPackages\apps` | the folder is deleted |

- Installed apps are found in `%LOCALAPPDATA%\<app>` (Velopack) and in Windows' list of installed programs, so apps you installed some other way show as installed too.
- The list of apps is one small file, `packages.json`, from [kreaton/WindowsApps](https://github.com/kreaton/WindowsApps). It is rebuilt there at about 0:00, 6:00, 12:00 and 18:00 CET/CEST, from the latest release of every public kreaton repository, so the app needs no GitHub login and never hits GitHub's rate limit. **Refresh** only fetches that file again, so an app released since the last rebuild isn't shown yet; the time of that rebuild is shown next to the buttons at the top. The store page and `packages.json` addresses can be changed in **Settings**.
- Settings and the cached list, page and icons are kept in `%LOCALAPPDATA%\KreatonPackages`.
- The version is shown in **About**, with the build time and commit.

## Credits

Made by Per Hejndorf, with Claude (Anthropic).

- [Velopack](https://velopack.io), for installs and updates of this app and most of the apps it installs

© 2026 Per Hejndorf

---

## For developers

The app is built with WPF on .NET 10, with the Fluent theme. It installs and updates itself with Velopack.

| Folder | What's there |
|---|---|
| `MainWindow` | Header, command bar, filters and sorting, the cards and their buttons |
| `AboutWindow`, `SettingsWindow` | About (version, links, update check) and Settings (the two addresses) |
| `Models/` | One app (`PackageItem`): its card, release, installed state and what the buttons do; the `packages.json` types and version comparison |
| `Services/` | The package list (`ManifestService`), the store page and its icons (`CatalogService`), installed apps, installing and uninstalling, exe icons, settings, this app's own updates |
| `Controls/CardGrid` | The panel that lays the cards out in equal columns |
| `KreatonPackages.Tests` | xUnit tests: version comparison, reading the store page |
| `tools/IconMaker` | Draws the icon, a bookcase, into `Assets/app.ico`, `kreatonpackages.png` (176 px, the store page's size) and `icon-512.png`: `dotnet run --project tools/IconMaker -- KreatonPackages` |

The job that writes `packages.json` four times a day (`tools/generate-packages.mjs` and `.github/workflows/packages-manifest.yml`) lives in [kreaton/WindowsApps](https://github.com/kreaton/WindowsApps), next to the store page. GitHub pauses scheduled workflows in a repository with no activity for 60 days; switch it on again under **Actions** if that happens.

To rebuild the list right away, for example after releasing several apps, run this once their release builds have finished (it needs the [GitHub CLI](https://cli.github.com), signed in with write access to that repository):

```powershell
gh workflow run packages-manifest.yml -R kreaton/WindowsApps
```

GitHub can keep serving the old file for about five minutes after that.

### Build and run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). You can also open `KreatonPackages.slnx` in a Visual Studio version that supports .NET 10.

```powershell
dotnet build KreatonPackages.slnx
```

```powershell
dotnet test KreatonPackages.Tests
```

### Releases

Every push to `main` builds, tests and publishes the next version as a GitHub release (`.github/workflows/release.yml`, which runs `KreatonPackages/BuildRelease.ps1` with [Velopack](https://velopack.io)). To push without releasing, add `[skip ci]` to the commit message. To build an installer locally without publishing, run `KreatonPackages\BuildRelease.ps1 -LocalOnly`. It needs the vpk tool at the same version as the Velopack package:

```powershell
dotnet tool install -g vpk --version 1.3.39-g8d2844f
```

The repository must stay public, because the update check reads its releases without logging in.

### Versioning

`BuildRelease.ps1` continues from the latest GitHub release and passes the version to the build; local builds are 1.0.0. The .NET SDK adds the git commit, and [`Directory.Build.props`](Directory.Build.props) stamps the build time.

## Changelog

See [CHANGELOG.md](https://github.com/kreaton/KreatonPackages/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

Kreaton Packages is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft, GitHub or any other rights holder. Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library and service the project uses, with version, licence, source and whether it was modified. It also records where the icon and images came from and how they are licensed.
<!-- notices:end -->
