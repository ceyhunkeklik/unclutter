<#
.SYNOPSIS
    Builds the unsigned MSIX packages for the Microsoft Store: one per architecture and a bundle of both.

.DESCRIPTION
    Builds src/Unclutter.App as an MSIX package (see src/Unclutter.App/Package.appxmanifest) for x64 and ARM64,
    then bundles them. The Store signs the package after certification, so nothing is signed here. An unsigned package
    cannot be installed by double-clicking it; see docs/msix.md for how to try it on a PC.

    The package version is four numbers with a zero last number for a final release (1.0.0 is 1.0.0.0), as the Store
    requires. A release candidate (1.0.0-rc.2) becomes 1.0.0.2: that is only for testing and the Store refuses it.

.PARAMETER OutputDirectory
    Where the .msix and .msixbundle files go. Created when missing.

.PARAMETER Version
    The SemVer version to package. Defaults to the version in Directory.Build.props.

.EXAMPLE
    ./installer/msix/New-Msix.ps1 -OutputDirectory ./dist
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [string] $Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$project = Join-Path $root 'src/Unclutter.App/Unclutter.App.csproj'
$manifestPath = Join-Path $root 'src/Unclutter.App/Package.appxmanifest'

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
if ($Version -notmatch '^(\d+)\.(\d+)\.(\d+)(?:-rc\.(\d+))?$') {
    throw "'$Version' is not X.Y.Z or X.Y.Z-rc.N."
}
$packageVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3]).$(if ($Matches[4]) { $Matches[4] } else { '0' })"

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (-not $makeappx) { throw 'makeappx.exe was not found. Install the Windows SDK.' }

$null = New-Item -ItemType Directory -Force $OutputDirectory
$OutputDirectory = (Resolve-Path $OutputDirectory).Path
$work = Join-Path ([IO.Path]::GetTempPath()) "unclutter-msix-$([guid]::NewGuid())"

# The version in the manifest must match the release; put it there for the build and restore the file afterwards.
$originalManifest = [IO.File]::ReadAllText($manifestPath)
try {
    $versioned = [regex]::Replace($originalManifest, '(<Identity\b[^>]*\bVersion=")[^"]*(")', "`${1}$packageVersion`${2}")
    [IO.File]::WriteAllText($manifestPath, $versioned)

    $bundleInput = Join-Path $work 'bundle'
    $null = New-Item -ItemType Directory -Force $bundleInput
    foreach ($pair in @(@{ Platform = 'x64'; Rid = 'win-x64' }, @{ Platform = 'ARM64'; Rid = 'win-arm64' })) {
        $packageDir = Join-Path $work $pair.Rid
        dotnet build $project -c Release "-p:Platform=$($pair.Platform)" -p:WindowsPackageType=MSIX `
            -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false -p:AppxBundle=Never `
            -p:AppxSymbolPackageEnabled=false "-p:AppxPackageDir=$packageDir\"
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        $built = Get-ChildItem $packageDir -Recurse -Filter *.msix | Select-Object -First 1
        if (-not $built) { throw "No .msix was built for $($pair.Platform)." }
        $name = "Unclutter-$Version-$($pair.Rid).msix"
        Copy-Item $built.FullName (Join-Path $OutputDirectory $name)
        Copy-Item $built.FullName (Join-Path $bundleInput $name)
    }

    $bundle = Join-Path $OutputDirectory "Unclutter-$Version.msixbundle"
    & $makeappx.FullName bundle /d $bundleInput /p $bundle /bv $packageVersion /o
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Get-ChildItem $OutputDirectory -Filter 'Unclutter-*.msix*' | ForEach-Object { Write-Host "$($_.Name)  $([math]::Round($_.Length / 1MB, 1)) MB" }
}
finally {
    [IO.File]::WriteAllText($manifestPath, $originalManifest)
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
