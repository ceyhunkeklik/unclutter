# Microsoft Store package (MSIX)

Unclutter can be built as an MSIX package for the Microsoft Store. The Store build is the same app as the portable
zip and the installer, with these differences:

- The Store installs and updates it, so it does not check GitHub for updates and Settings hides the update options
  (`PackageIdentity.IsPackaged`).
- Registry and file writes are not virtualized (`desktop6:RegistryWriteVirtualization` and
  `FileSystemWriteVirtualization` are `disabled`, with the `unvirtualizedResources` capability). Without that,
  Windows would send the app's changes to a private copy, and removing another app's leftovers would do nothing.
- It needs the `runFullTrust` capability, because it runs other apps' uninstallers and removes files and registry
  keys outside its own package. Expect the Store review to ask what that is for.
- The elevated helper starts through the execution alias `Unclutter.exe` (see `PackageIdentity.ExecutionAlias`),
  because Windows does not start a program inside a package by its path.

The package is self-contained: it carries the .NET runtime and the Windows App SDK, so it needs nothing installed
and the listing does not have to disclose a dependency (Store policy 10.2.4.1).

## Build the packages

```powershell
./installer/msix/New-Msix.ps1 -OutputDirectory ./dist
```

This needs the Windows SDK (for `makeappx`) and writes `Unclutter-<version>-win-x64.msix`,
`Unclutter-<version>-win-arm64.msix` and `Unclutter-<version>.msixbundle`. The packages are not signed: the Store
signs them after certification. The **MSIX** workflow runs the same script; start it by hand on a release tag and
download the `unclutter-msix` artifact.

The package version is the release version with a fourth number: `1.0.0` becomes `1.0.0.0`. The Store needs the last
number to be zero and no pre-release label, so only final releases can be submitted. A release candidate becomes
`1.0.0.2` (for `rc.2`), which is for testing only.

## Before the first submission

The name **Unclutter** is reserved in Partner Center, and `src/Unclutter.App/Package.appxmanifest` carries its
**Product identity** values: `Identity` `Name` and `Publisher`. `PublisherDisplayName` is the publisher display name
of the Partner Center account, whose spelling can differ from the Product identity page. The Store rejects a
package whose identity or publisher name differs, so change them only if the reserved name or the account changes. They are not secrets: every package
contains them. Keep secrets such as submission API client secrets out of the repository.

1. Build the packages for the final release and upload the `.msixbundle`.
2. Fill in the listing. The privacy policy URL is `PRIVACY.md` in the repository.

## Try the package on a PC

An unsigned package does not install by double-click. To try it, register the extracted package in developer mode:

```powershell
# Settings > System > For developers > Developer Mode must be on.
Expand-Archive ./dist/Unclutter-<version>-win-x64.msix ./unpacked
Add-AppxPackage -Register ./unpacked/AppxManifest.xml
# Remove it again with:
Get-AppxPackage 49092CeyhunKEKLK.Unclutter | Remove-AppxPackage
```

Check that the app starts, that uninstalling an app for all users shows the UAC prompt and works, that removing a
leftover registry key really removes it, and that Settings has no update options.
