<#
.SYNOPSIS
    Writes the Windows Package Manager (winget) manifest for a published Unclutter release.

.DESCRIPTION
    Downloads the release's MSI installers from GitHub, reads each installer's ProductCode, and writes the three
    manifest files that microsoft/winget-pkgs expects (version, installer, default locale). The SHA-256 hashes come
    from the downloaded files, so they match what winget will download. See docs/winget.md.

.PARAMETER Version
    The release version without the leading v, such as 1.0.0 or 1.0.0-rc.2.

.PARAMETER OutputDirectory
    Where the three .yaml files go. Created when missing.

.EXAMPLE
    ./installer/winget/New-WingetManifest.ps1 -Version 1.0.0 -OutputDirectory ./winget-out
    winget validate ./winget-out
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$identifier = 'CeyhunKeklik.Unclutter'
$repository = 'ceyhunkeklik/unclutter'
$tag = "v$Version"
$baseUrl = "https://github.com/$repository/releases/download/$tag"
$manifestVersion = '1.10.0'

function Get-MsiProperty([string] $Path, [string] $Name) {
    # Windows Installer COM API; the MSI is opened read-only.
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($Path, 0))
    $view = $database.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $database, @("SELECT Value FROM Property WHERE Property = '$Name'"))
    $view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null) | Out-Null
    $record = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)
    if ($null -eq $record) { throw "$Path has no $Name property." }
    $record.GetType().InvokeMember('StringData', 'GetProperty', $null, $record, 1)
}

$download = Join-Path ([IO.Path]::GetTempPath()) "unclutter-winget-$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $download | Out-Null
try {
    $installers = foreach ($architecture in 'x64', 'arm64') {
        $name = "Unclutter-$Version-win-$architecture-setup.msi"
        $file = Join-Path $download $name
        Invoke-WebRequest -Uri "$baseUrl/$name" -OutFile $file
        [pscustomobject]@{
            Architecture = $architecture
            Url          = "$baseUrl/$name"
            Sha256       = (Get-FileHash $file -Algorithm SHA256).Hash.ToUpperInvariant()
            ProductCode  = Get-MsiProperty $file 'ProductCode'
        }
    }
}
finally {
    Remove-Item $download -Recurse -Force -ErrorAction SilentlyContinue
}

$null = New-Item -ItemType Directory -Force $OutputDirectory
$prefix = Join-Path $OutputDirectory $identifier
$header = "# yaml-language-server: `$schema=https://aka.ms/winget-manifest.{0}.{1}.schema.json`n"

$entries = ($installers | ForEach-Object {
    @"
- Architecture: $($_.Architecture)
  InstallerUrl: $($_.Url)
  InstallerSha256: $($_.Sha256)
  ProductCode: '$($_.ProductCode)'
"@
}) -join "`n"

$files = [ordered]@{
    "$prefix.yaml"              = (($header -f 'version', $manifestVersion) + @"
PackageIdentifier: $identifier
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $manifestVersion
"@)
    "$prefix.installer.yaml"    = (($header -f 'installer', $manifestVersion) + @"
PackageIdentifier: $identifier
PackageVersion: $Version
InstallerType: wix
Scope: machine
InstallModes:
- interactive
- silent
- silentWithProgress
UpgradeBehavior: install
MinimumOSVersion: 10.0.19041.0
Installers:
$entries
ManifestType: installer
ManifestVersion: $manifestVersion
"@)
    "$prefix.locale.en-US.yaml" = (($header -f 'defaultLocale', $manifestVersion) + @"
PackageIdentifier: $identifier
PackageVersion: $Version
PackageLocale: en-US
Publisher: Ceyhun Keklik
PublisherUrl: https://github.com/ceyhunkeklik
PublisherSupportUrl: https://github.com/$repository/issues
PackageName: Unclutter
PackageUrl: https://github.com/$repository
License: MIT
LicenseUrl: https://github.com/$repository/blob/$tag/LICENSE
Copyright: Copyright (c) 2026 Unclutter contributors
ShortDescription: Free, open-source app uninstaller that also removes leftover files, folders, shortcuts and registry entries.
Description: Unclutter runs an app's own uninstaller, then finds leftovers and removes the ones you approve. Files go to the Recycle Bin and registry keys are backed up first.
Tags:
- cleanup
- leftovers
- uninstaller
ReleaseNotesUrl: https://github.com/$repository/releases/tag/$tag
ManifestType: defaultLocale
ManifestVersion: $manifestVersion
"@)
}

foreach ($path in $files.Keys) {
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $OutputDirectory) (Split-Path $path -Leaf)), ($files[$path].TrimEnd() + "`n"))
}
Write-Host "Wrote $($files.Count) manifest files to $OutputDirectory. Check them with: winget validate $OutputDirectory"
