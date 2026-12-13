# Windows Package Manager (winget)

Unclutter's manifests belong in [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs), not in this
repository. `installer/winget/New-WingetManifest.ps1` writes them for a published release: it downloads the two MSI
installers, takes the SHA-256 hash and the ProductCode from each file, and writes the three files winget expects.

## Make the manifest for a release

```powershell
./installer/winget/New-WingetManifest.ps1 -Version 1.0.0 -OutputDirectory ./winget-out
winget validate ./winget-out
```

`-Version` is the release version without the `v`. The release must already be published, because the script
downloads its installers.

## Submit it

1. Fork `microsoft/winget-pkgs` and copy the three files to
   `manifests/c/CeyhunKeklik/Unclutter/<version>/`.
2. Optionally test the install on a machine you do not mind changing: `winget install --manifest ./winget-out`.
3. Open a pull request. winget-pkgs checks the manifest and scans the installers automatically.

Once the first version is accepted, later versions can be submitted with
`wingetcreate update CeyhunKeklik.Unclutter --version <version> --urls <x64 msi url> <arm64 msi url> --submit`.

## Things to know

- The installers are not code-signed. winget-pkgs runs its own checks on the download URL; if one rejects the
  package, the pull request says why.
- Submit final releases. Whether winget-pkgs accepts pre-release versions such as `1.0.0-rc.1` was not confirmed.
- winget users get the same MSI as the Releases page, so the app's own update check works the same way.
