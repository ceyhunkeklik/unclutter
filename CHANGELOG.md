# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- The Microsoft Store package uses the publisher display name of the Partner Center account, which the Store
  checks when a package is uploaded.
- The Microsoft Store package includes the .NET runtime, so it runs on a PC that has no .NET installed.

## [1.0.0] - 2026-12-13

The first stable release, with the same code as the third release candidate (`1.0.0-rc.3`).

### Added

- **Installed apps list**
  - Lists desktop apps (machine-wide 64-bit and 32-bit, and per user) and Microsoft Store / MSIX packages.
  - Search by name or publisher, sort by name, size or install date, and filter by app type.
  - System components, runtimes and drivers are hidden unless you ask for them.
- **Side panel:** click an app to see what it has on your PC, with sizes, then uninstall it after you confirm.
- **Drag and drop:** drop a program, a shortcut (including MSI advertised shortcuts) or an install folder on the
  window to find the app it belongs to, or choose a file with a picker.
- **Uninstall with the app's own uninstaller**
  - Quiet mode, on by default, runs Windows Installer, Inno Setup, NSIS, WiX Burn and Squirrel uninstallers
    without their windows. Switches are never guessed, and if a quiet uninstall fails you can retry with the
    uninstaller's window.
  - Before uninstalling, the app's running programs are offered to be closed.
  - MSIX packages are removed by Windows for your account.
- **Batch uninstall:** select several apps and uninstall them one after another, then review all leftovers
  together.
- **Leftover scan:** after an uninstall, Unclutter looks at:
  - install, AppData, ProgramData and Program Files folders;
  - Start menu and desktop shortcuts;
  - Software registry keys and the uninstall entry.

  Every finding shows a confidence and a reason. Shared and system locations, and anything belonging to another
  installed app, are never offered.
- **Leftovers of removed apps:** finds broken shortcuts, empty folders and keys, orphaned Program Files folders,
  broken uninstall entries and the data of removed app packages. Nothing starts selected.
- **Safe cleanup**
  - Nothing is removed without your confirmation.
  - Files go to the Recycle Bin.
  - Registry keys are exported as `.reg` files to `%LocalAppData%\Unclutter\Backups` first.
  - Files in use are reported by name.
- **Protection:** system components, Microsoft runtimes and Windows parts, drivers and framework packages are
  never offered. You can protect more apps by name.
- **Least privilege:** the app runs with your normal rights. A small elevated helper starts with a UAC prompt
  only when a task needs administrator rights, and it checks every request again.
- **Settings**
  - Light, dark or Windows theme.
  - Language.
  - Dry run.
  - Quiet uninstall.
  - Recycle Bin and registry backup switches, with warnings when they are off.
  - Protected apps.
  - Links to the logs and backups.
- **First-run tour:** a short three-step tour that can be skipped.
- **29 languages,** with a mirrored layout for Arabic and Hebrew. The app follows the Windows display language or
  the one chosen in Settings.
- **Downloads:** self-contained portable zips and Windows Installer packages for x64 and arm64, with no runtime to
  install.
- **Logging:** every operation is logged to `%LocalAppData%\Unclutter\Logs`. Unexpected errors are logged and
  shown, not hidden.
- **Update check** (Settings, on by default): when Unclutter starts, it asks GitHub whether a newer version exists and,
  if so, shows a bar at the top of the window. An installed copy downloads the new installer, checks it against the
  SHA-256 hash GitHub lists, and starts it; Windows asks for approval and Unclutter closes so the installer can replace
  its files. A portable copy links to the release page. Nothing is downloaded until you choose to. **Check now** in
  Settings checks on demand. Pre-releases are not offered.
- **Privacy:** no telemetry. The only network connection is the optional update check, which you can turn off in Settings.
- **Verify a download:** every release has a `SHA256SUMS.txt` and a build provenance attestation for each file, so you can
  check that a download was built from this repository by GitHub Actions.
- **Microsoft Store package:** an MSIX package can be built for the Store. A Store copy is updated by the Store, so it
  does not check GitHub for updates and Settings hides the update options.

## [1.0.0-rc.3] - 2026-12-13

The third release candidate. It fixes a false failure when cleaning related registry keys and adds a Microsoft Store
package build.

### Added

- A Microsoft Store package (MSIX) can be built for final releases. A Store copy is updated by the Store, so it
  does not check GitHub for updates and Settings hides the update options.

### Fixed

- Cleanup no longer reports a failure for a registry key that was already removed together with its parent key,
  for example when both `Software\Vendor` and `Software\Vendor\App` were selected.

## [1.0.0-rc.2] - 2026-12-13

The second release candidate. It adds ways to verify a download.

### Added

- Releases include `SHA256SUMS.txt` and a build provenance attestation for every download, so you can check that
  a file was built from this repository by GitHub Actions.

## [1.0.0-rc.1] - 2026-12-13

The first release candidate.

### Added

- **Installed apps list**
  - Lists desktop apps (machine-wide 64-bit and 32-bit, and per user) and Microsoft Store / MSIX packages.
  - Search by name or publisher, sort by name, size or install date, and filter by app type.
  - System components, runtimes and drivers are hidden unless you ask for them.
- **Side panel:** click an app to see what it has on your PC, with sizes, then uninstall it after you confirm.
- **Drag and drop:** drop a program, a shortcut (including MSI advertised shortcuts) or an install folder on the
  window to find the app it belongs to, or choose a file with a picker.
- **Uninstall with the app's own uninstaller**
  - Quiet mode, on by default, runs Windows Installer, Inno Setup, NSIS, WiX Burn and Squirrel uninstallers
    without their windows. Switches are never guessed, and if a quiet uninstall fails you can retry with the
    uninstaller's window.
  - Before uninstalling, the app's running programs are offered to be closed.
  - MSIX packages are removed by Windows for your account.
- **Batch uninstall:** select several apps and uninstall them one after another, then review all leftovers
  together.
- **Leftover scan:** after an uninstall, Unclutter looks at:
  - install, AppData, ProgramData and Program Files folders;
  - Start menu and desktop shortcuts;
  - Software registry keys and the uninstall entry.

  Every finding shows a confidence and a reason. Shared and system locations, and anything belonging to another
  installed app, are never offered.
- **Leftovers of removed apps:** finds broken shortcuts, empty folders and keys, orphaned Program Files folders,
  broken uninstall entries and the data of removed app packages. Nothing starts selected.
- **Safe cleanup**
  - Nothing is removed without your confirmation.
  - Files go to the Recycle Bin.
  - Registry keys are exported as `.reg` files to `%LocalAppData%\Unclutter\Backups` first.
  - Files in use are reported by name.
- **Protection:** system components, Microsoft runtimes and Windows parts, drivers and framework packages are
  never offered. You can protect more apps by name.
- **Least privilege:** the app runs with your normal rights. A small elevated helper starts with a UAC prompt
  only when a task needs administrator rights, and it checks every request again.
- **Settings**
  - Light, dark or Windows theme.
  - Language.
  - Dry run.
  - Quiet uninstall.
  - Recycle Bin and registry backup switches, with warnings when they are off.
  - Protected apps.
  - Links to the logs and backups.
- **First-run tour:** a short three-step tour that can be skipped.
- **29 languages,** with a mirrored layout for Arabic and Hebrew. The app follows the Windows display language or
  the one chosen in Settings.
- **Downloads:** self-contained portable zips and Windows Installer packages for x64 and arm64, with no runtime to
  install.
- **Logging:** every operation is logged to `%LocalAppData%\Unclutter\Logs`. Unexpected errors are logged and
  shown, not hidden.
- **Update check** (Settings, on by default): when Unclutter starts, it asks GitHub whether a newer version exists and,
  if so, shows a bar at the top of the window. An installed copy downloads the new installer, checks it against the
  SHA-256 hash GitHub lists, and starts it; Windows asks for approval and Unclutter closes so the installer can replace
  its files. A portable copy links to the release page. Nothing is downloaded until you choose to. **Check now** in
  Settings checks on demand. Pre-releases are not offered.
- **Privacy:** no telemetry. The only network connection is the optional update check, which you can turn off in Settings.

[Unreleased]: https://github.com/ceyhunkeklik/unclutter/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/ceyhunkeklik/unclutter/compare/v1.0.0-rc.3...v1.0.0
[1.0.0-rc.3]: https://github.com/ceyhunkeklik/unclutter/compare/v1.0.0-rc.2...v1.0.0-rc.3
[1.0.0-rc.2]: https://github.com/ceyhunkeklik/unclutter/compare/v1.0.0-rc.1...v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/ceyhunkeklik/unclutter/releases/tag/v1.0.0-rc.1
