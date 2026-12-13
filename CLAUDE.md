# CLAUDE.md

Guidance for AI coding agents working in this repository.

## Project

Unclutter is a free, open-source app uninstaller for Windows, built with
WinUI 3 (Windows App SDK) on .NET 11. It runs an app's own uninstaller, then
finds leftover files, folders, shortcuts and registry entries and removes the
ones the user approves, in a recoverable way.

## Layout

- `src/Unclutter.Core`: models and interfaces, no platform code
- `src/Unclutter.Engine`: Windows implementations (registry, uninstaller,
  leftover scanning, cleanup)
- `src/Unclutter.App`: WinUI 3 app (views, view models, UI services)
- `tests/Unclutter.Engine.Tests`: xUnit v3 + AwesomeAssertions

## Build and test

```powershell
dotnet restore
dotnet build -c Release -p:Platform=x64
dotnet test -c Release -p:Platform=x64
```

The build treats warnings as errors; keep it at zero warnings. Package
versions live in `Directory.Packages.props` (central package management).
Ask before adding a new dependency.

## Conventions

- All code, comments, commit messages and docs are in English.
- C#: file-scoped namespaces, nullable enabled, follow `.editorconfig`.
- MVVM with CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]`);
  services are registered in the Generic Host in `App.xaml.cs`.
- UI text goes in `Strings/<culture>/Resources.resw` (en-US first).
- Use built-in controls and `ThemeResource`; no hard-coded colors. Spacing
  follows a 4/8/12/16/24 px grid. Set `AutomationProperties.Name` where a
  control has no visible text; everything must be keyboard accessible.

## Branching and commits

- GitHub Flow: branch from `main` as `feat/`, `fix/`, `chore/`, `docs/`,
  `refactor/`, `test/` or `ci/` plus a short name. No direct commits to `main`.
- Conventional Commits, scopes: `app`, `ui`, `core`, `engine`, `tests`, `ci`,
  `docs`, `repo`. Imperative subject, at most 72 characters, no trailing
  period. Every commit must build.
- Pull requests use the template and are squash merged by a maintainer.
- Never force push to `main`. Ask before pushing or opening a pull request.

## Safety principles (non-negotiable)

1. Nothing is deleted without explicit user confirmation.
2. Files and folders are moved to the Recycle Bin, never deleted outright,
   unless the user turns that off in Settings after a warning (default on).
3. Registry keys are exported as `.reg` files to
   `%LocalAppData%\Unclutter\Backups\<timestamp>\` before removal, unless the
   user turns that off in Settings after a warning (default on).
4. Protected entries are never offered for removal: `SystemComponent=1`,
   Microsoft/Windows components, drivers, VC++ and .NET runtimes. Users can
   protect more apps in Settings; the built-in rules cannot be removed.
5. Every operation is logged (`%LocalAppData%\Unclutter\Logs`).
6. Engine tests never delete anything on the real system: the file system and
   registry are abstracted and tests use in-memory fakes. The engine supports
   a dry-run mode.

Additional leftover rules: shared or system locations themselves (`Windows`,
`System32`, `Microsoft`, `Common Files`, `Microsoft Shared`, ...) are never
removed; nothing under another installed app's install location is offered;
a publisher folder is offered only when no other app from that publisher is
installed.

Never run anything that deletes real files or registry entries outside the
repository without asking first.

## Original work

No code is copied from other projects; all code is original.

## Private files

Internal planning files (`PROJECT_BRIEF.md`, `docs/internal/`) are ignored by
git and must never be committed. Do not put secrets, personal paths, user
names or email addresses in tracked files.
