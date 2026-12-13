# Contributing to Unclutter

Thanks for your interest in improving Unclutter! This document explains how to
build the project and how changes get merged.

## Prerequisites

- Windows 10 version 2004 (build 19041) or later, x64 or arm64
- [.NET 11 SDK](https://dotnet.microsoft.com/download) (the exact version is
  pinned in `global.json`)
- Optional: Visual Studio 2026 with the *WinUI application development*
  workload, for XAML editing and debugging

## Build and test

```powershell
dotnet restore
dotnet build -c Release -p:Platform=x64
dotnet test -c Release -p:Platform=x64
```

To build the Windows Installer package, publish the app and then build the
installer project (WiX 5; later WiX versions ask projects that earn money to
accept a maintenance fee agreement, so the project stays on WiX 5):

```powershell
dotnet publish src/Unclutter.App/Unclutter.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o publish/win-x64
dotnet build installer/Unclutter.Installer.wixproj -c Release -p:Platform=x64 -p:PublishDir="$PWD\publish\win-x64\"
```

The app starts without administrator rights. Uninstalling an app installed
for all users, or removing leftovers outside your profile, starts the elevated
helper and shows a UAC prompt; see docs/privilege-separation.md.

## Versioning

The version follows SemVer 2.0.0 and is set only in `Directory.Build.props`. Release candidates are `X.Y.Z-rc.N`.
A release is made by pushing a matching tag, such as `v1.0.0-rc.1`. Only a maintainer pushes tags.

The installer maps the version to a numeric Windows Installer version that keeps upgrades in order. MSIX (the
Microsoft Store, for final 1.x releases only) needs a four-number version with no pre-release label. See
docs/versioning.md.

After a final release, `installer/winget/New-WingetManifest.ps1` writes its winget manifest (see docs/winget.md).

## Workflow

Unclutter uses [GitHub Flow](https://docs.github.com/get-started/using-github/github-flow):

1. Create a branch from `main` with one of these prefixes:
   `feat/`, `fix/`, `chore/`, `docs/`, `refactor/`, `test/`, `ci/`,
   followed by a short name, for example `feat/app-inventory`.
2. Commit your changes. Every commit must build.
3. Open a pull request against `main` and fill in the template.
4. CI must pass. A maintainer reviews the change and **squash merges** it.
   The branch is deleted after merging.

Never force push to `main`.

## Commit messages

Commits follow [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<scope>): <subject>
```

- **Types:** `feat`, `fix`, `chore`, `docs`, `refactor`, `test`, `ci`, `perf`,
  `style`, `build`
- **Scopes:** `app`, `ui`, `core`, `engine`, `tests`, `ci`, `docs`, `repo`
- **Subject:** English, imperative mood ("add", not "added"), at most 72
  characters, no trailing period

Examples:

```
feat(engine): read uninstall entries from the registry
fix(ui): keep the search box focused after sorting
```

## Code style

- Follow `.editorconfig`; the build treats warnings as errors.
- File-scoped namespaces, nullable reference types enabled.
- MVVM with CommunityToolkit.Mvvm; keep logic out of code-behind.
- UI text lives in `.resw` resource files, never hard-coded in XAML or C#.
  Add new text to `Strings/en-US/Resources.resw` first, then to every other
  language folder (an untranslated string falls back to English). Text with a
  count uses plural forms: `Key_One` and `Key_Other`, plus `Key_Few`,
  `Key_Many` and `Key_Two` where the language's CLDR rules need them (Russian,
  Ukrainian, Polish, Czech, Romanian, Arabic, Hebrew), read with
  `ResourceStrings.Plural`. A new language also needs its tag in
  `AppLanguages.Supported` and its rule in `PluralRules`.
- Translations other than English and Turkish were written without a native
  speaker's review; corrections are welcome.
- Use `ThemeResource` brushes; no hard-coded colors.
- Set `AutomationProperties.Name` on interactive controls without visible text.

## Safety rules

Unclutter deletes files and registry entries, so the engine is held to strict
rules:

- Nothing is deleted without explicit user confirmation.
- Files and folders go to the Recycle Bin; registry keys are exported to a
  `.reg` backup before removal.
- Tests never touch the real file system or registry: use the in-memory
  abstractions.

## Original work

No code is copied from other projects; all code is original. Contributions
must be your own work and are licensed under the [MIT License](LICENSE).
