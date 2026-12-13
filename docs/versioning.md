# Versioning

Unclutter uses [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html).

- The version is set in one place: `<Version>` in `Directory.Build.props`.
  - The app's Settings page and its logs show the full string, such as `1.0.0-rc.1`.
  - The SDK derives the numeric assembly and file versions (`1.0.0.0`) from it.
- Release candidates use the `rc.N` pre-release label: `1.0.0-rc.1`, `1.0.0-rc.2`, and so on. The dot matters:
  - SemVer compares `rc.10` and `rc.2` as numbers, so `rc.10` comes after `rc.2`.
  - Without the dot, `rc10` and `rc2` would be compared as text, and `rc10` would come first.
- A release is made by pushing a tag `v` plus the version, such as `v1.0.0-rc.1`. The release workflow:
  - refuses a tag that is not a valid SemVer 2.0.0 version;
  - refuses a tag that does not match `Directory.Build.props`;
  - publishes a version with a pre-release label as a GitHub pre-release, not as the latest release.
- Asset names use the full version:
  - `Unclutter-1.0.0-rc.1-win-x64-portable.zip`
  - `Unclutter-1.0.0-rc.1-win-x64-setup.msi`

## Windows Installer version

Windows Installer has two limits:
- a ProductVersion is numbers only, with no pre-release label;
- upgrades compare only the first three fields (at most 255.255.65535).

To keep the label's ordering, the installer maps the SemVer version like this:

| SemVer         | ProductVersion          | Example                |
| -------------- | ----------------------- | ---------------------- |
| `X.Y.Z-rc.N`   | `X.Y.(Z × 100 + N)`     | `1.0.0-rc.1` → `1.0.1` |
| `X.Y.Z`        | `X.Y.(Z × 100 + 99)`    | `1.0.0` → `1.0.99`     |

So `1.0.0-rc.1` < `1.0.0-rc.2` < `1.0.0` < `1.0.1-rc.1` (`1.0.101`) < `1.0.1` (`1.0.199`).

Each newer package replaces the older one in place (`MajorUpgrade`), and installing an older package over a newer one
is refused.

The installer build fails for a version it cannot map:
- any pre-release label other than `rc.1` to `rc.98`;
- build metadata (`+...`);
- a patch number above 654.

Apps and Features shows the mapped number. A pre-release therefore puts its full version in its name, such as
"Unclutter 1.0.0-rc.1".

## Microsoft Store

The app goes to the Microsoft Store only from the final 1.x releases, not for release candidates. MSIX package
versions are four numbers without a pre-release label, so a Store build of `1.x.y` will use a numeric version such as
`1.x.y.0`. `installer/msix/New-Msix.ps1` builds it (see docs/msix.md).
