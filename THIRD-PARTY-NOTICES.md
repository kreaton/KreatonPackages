# Third-party notices

**Kreaton Packages** is © 2026 Per Hejndorf and is licensed under the [MIT License](LICENSE), except where stated below. This file lists the third-party components and assets it uses, each under its own licence. Licence texts and copyright notices are kept by the upstream projects at the *Source* links; where a licence requires its notice to travel with binaries, the upstream package already carries it.

_Last reviewed: 2026-12-16. Versions are the ones resolved in this repository at that date; Dependabot keeps them current, so check the project files for the exact version of a given release._

## Libraries included in the application

| Library | Version | Licence | Source | Modified |
|---|---|---|---|---|
| Velopack | 1.3.39-g8d2844f | MIT | [NuGet](https://www.nuget.org/packages/Velopack/1.3.39-g8d2844f) · [source](https://github.com/velopack/velopack) | No |

## Used only to build and test, not included

| Library | Licence | Source |
|---|---|---|
| xUnit | Apache-2.0 | [xunit/xunit](https://github.com/xunit/xunit) |
| Microsoft.NET.Test.Sdk | MIT | [microsoft/vstest](https://github.com/microsoft/vstest) |
| coverlet.collector | MIT | [coverlet-coverage/coverlet](https://github.com/coverlet-coverage/coverlet) |

## Assets

| Asset | Licence | Notes |
|---|---|---|
| App icon (`KreatonPackages/Assets/app.ico`, `kreatonpackages.png`, `icon-512.png`) | MIT, as this repository | Drawn in code by `tools/IconMaker` |
| Buy Me a Coffee button (`KreatonPackages/Assets/bmc-button.png`) | Buy Me a Coffee brand asset | Used as a link to the author's page |
| App icons, names and descriptions shown on the cards | Each app's own repository | Downloaded at run time from [the store page](https://kreaton.github.io/WindowsApps/), not included |
| Fonts: Source Serif 4, Fredoka, Nunito | SIL Open Font License 1.1 | Used by name when installed on the PC; Windows' own fonts otherwise. Not included |

## Services used at run time

| Service | What for |
|---|---|
| GitHub (`raw.githubusercontent.com`, `github.com` releases) | The package list (`packages.json`), the apps' release files and this app's own updates |
| GitHub Pages (`kreaton.github.io`) | The store page with the apps' cards and icons |

## Runtime requirements, not included

| Component | Licence | Source |
|---|---|---|
| .NET 10 Desktop Runtime | MIT | [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0); the installer adds it when missing |
