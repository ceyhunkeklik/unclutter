# Unclutter

**Uninstall Windows apps completely, and safely.**

Unclutter runs an app's own uninstaller, then finds what it left behind: files, folders, shortcuts and registry
entries. You decide what goes, and everything it removes can be restored.

[![Build](https://github.com/ceyhunkeklik/unclutter/actions/workflows/build.yml/badge.svg)](https://github.com/ceyhunkeklik/unclutter/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/ceyhunkeklik/unclutter?include_prereleases&sort=semver)](https://github.com/ceyhunkeklik/unclutter/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4.svg)](#requirements)
[![Architectures](https://img.shields.io/badge/arch-x64%20%7C%20arm64-555.svg)](#download)

<p align="center">
  <img src="docs/images/first-run.png" width="32%" alt="The installed apps list with the first step of the first-run tour" />
  <img src="docs/images/app-details.png" width="32%" alt="The side panel showing what an app has on the PC, with Uninstall and Cancel buttons" />
  <img src="docs/images/settings.png" width="32%" alt="Settings with theme, language, dry run, quiet uninstall, Recycle Bin and registry backup options" />
</p>

https://github.com/user-attachments/assets/66750efe-0729-48d6-b56f-61cba0475f4f

## A native Windows app

Unclutter is built from the ground up on the current Microsoft stack for Windows desktop apps:

- **WinUI 3 and the Windows App SDK 2.7.** The interface is XAML that Windows draws itself, with Fluent design,
  Mica, and light and dark themes. It bundles no browser engine and runs no JavaScript.
- **.NET 11 and C# 15,** with MVVM (CommunityToolkit.Mvvm) and the .NET Generic Host.
- **Native x64 and arm64 builds.** The downloads are self-contained, so there is no runtime to install.
- **Least privilege by design.** The window runs with your normal rights. A small elevated helper starts only
  when a task needs administrator rights, and it checks every request
  ([how it works](docs/privilege-separation.md)).

Measured on a laptop with an Intel Core i9-13900HX, 32 GB RAM, an NVMe SSD and 652 uninstall entries, over six
starts of the x64 release build:

| | Median |
| --- | --- |
| Start to window on screen | 0.5 s |
| Start to a fully loaded app list (652 entries) | 1.4 s |
| Memory (working set) while idle | about 225 MB |
| Portable zip / installer download | 71 MB / 60 MB |

## Features

- **Every app in one list:** desktop apps, for all users and for you, and Microsoft Store (MSIX) apps. Search,
  sort by name, size or install date, and filter by type.
- **See before you remove:** click an app and a side panel shows what it has on your PC, with sizes.
- **Drag and drop:** drop a program, a shortcut or an install folder on the window to find the app it belongs to.
- **Quiet uninstall:** Windows Installer, Inno Setup, NSIS, WiX Burn and Squirrel uninstallers run without their
  windows. If one does not finish the job, retry with its window.
- **Running apps are closed first,** after you confirm.
- **Leftover scan:**
  - install and data folders, shortcuts, registry keys and uninstall entries;
  - every finding comes with a confidence and the reason it was found.
- **Leftovers of apps you removed long ago:** broken shortcuts, empty folders and keys, orphaned program folders
  and broken uninstall entries.
- **Batch uninstall:** select several apps and remove them one after another, then review all the leftovers
  together.
- **29 languages,** including Arabic and Hebrew with a mirrored layout.

## Why Unclutter

Removing software should never cost you data. These rules are built in:

- **Nothing is removed without your confirmation.** Only high-confidence findings start selected.
- **Files go to the Recycle Bin.** They are not deleted outright.
- **Registry keys are backed up** as `.reg` files before they are removed.
- **Dry run** shows what would happen without starting an uninstaller or removing anything.
- **Protected by default:** system components, Microsoft runtimes and Windows parts, drivers and shared system
  folders are never offered. You can protect more apps.
- **Every operation is logged** on your PC.
- **No telemetry:** the only network connection is an update check with GitHub at start, which you can turn off ([privacy](PRIVACY.md)).

## How it works

1. **Pick an app** from the list, or drop it on the window.
2. **Uninstall:** Unclutter closes the app if it is running, then runs its own uninstaller, quietly when it can.
3. **Review the leftovers.** Each one shows a confidence and the reason it was found.
4. **Clean up.** The items you choose go to the Recycle Bin or a `.reg` backup, so they can be restored.

## Download

Get the latest version from [Releases](https://github.com/ceyhunkeklik/unclutter/releases):

| File | What it is |
| --- | --- |
| `Unclutter-<version>-win-x64-setup.msi` | Installer for most PCs: installs to Program Files and adds a Start menu shortcut |
| `Unclutter-<version>-win-arm64-setup.msi` | Installer for Arm PCs |
| `Unclutter-<version>-win-x64-portable.zip` | Portable: extract anywhere and run `Unclutter.exe` |
| `Unclutter-<version>-win-arm64-portable.zip` | Portable for Arm PCs |

- **Release candidates** such as `1.0.0-rc.1` are published as pre-releases.
- **Unsigned builds:** the builds are not code-signed yet, so Windows SmartScreen may warn before the first start.
  Choose **More info**, then **Run anyway**.
- **Verify a download:** each release has a `SHA256SUMS.txt` (check it with `sha256sum -c SHA256SUMS.txt`, or
  `Get-FileHash <file>` in PowerShell), and every file has a build provenance attestation that proves it was built
  from this repository by GitHub Actions: `gh attestation verify <file> --repo ceyhunkeklik/unclutter`.
- **Your data:** settings, logs and registry backups are kept in `%LocalAppData%\Unclutter`. Uninstalling
  Unclutter keeps them.

### Requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11
- An x64 or arm64 PC

## Building from source

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) on Windows.

```powershell
git clone https://github.com/ceyhunkeklik/unclutter.git
cd unclutter
dotnet build -c Release -p:Platform=x64
dotnet test -c Release -p:Platform=x64
```

[CONTRIBUTING.md](CONTRIBUTING.md) explains how to build the installer.
[docs/versioning.md](docs/versioning.md) explains how versions and releases work: Unclutter follows
[Semantic Versioning](https://semver.org).

## Roadmap

- Code-signed builds
- Microsoft Store release with the final 1.x version
- More languages and leftover rules, driven by feedback

## Contributing

Contributions are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md) and the
[Code of Conduct](CODE_OF_CONDUCT.md). To report a security issue, see [SECURITY.md](SECURITY.md).

## License

Unclutter is [MIT licensed](LICENSE). Third-party components are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The Unclutter name and logo are not covered by the MIT License;
see [TRADEMARKS.md](TRADEMARKS.md).
