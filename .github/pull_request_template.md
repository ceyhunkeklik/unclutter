## What changed

<!-- A short summary of the change. -->

## Why

<!-- The problem this solves or the issue it closes (for example, "Closes #12"). -->

## How tested

<!-- Commands you ran, manual steps, and what you checked. -->

## Screenshots

<!-- Required for UI changes: before and after, light and dark theme if relevant. -->

## Checklist

- [ ] The title follows Conventional Commits (`type(scope): subject`)
- [ ] `dotnet build -c Release -p:Platform=x64` passes with no warnings
- [ ] `dotnet test` passes
- [ ] New engine logic has tests that use the in-memory file system and registry
- [ ] UI text is in `.resw` resources; no hard-coded colors
- [ ] Nothing is deleted without user confirmation, and deletions are recoverable
- [ ] `CHANGELOG.md` is updated under *Unreleased*
