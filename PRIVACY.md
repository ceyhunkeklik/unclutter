# Privacy policy

_Last updated: 2026-12-13_

Unclutter does not collect, send or share any personal data.

## What Unclutter does not do

- It sends no telemetry, analytics or crash reports and shows no ads.
- It has no accounts and asks for no personal information.

## Update check

The only network connection Unclutter makes on its own is the update check.
When Unclutter starts, it asks GitHub's public API
(`api.github.com/repos/ceyhunkeklik/unclutter/releases/latest`) whether a newer
version exists. Like any web request, this tells GitHub your IP address and
that Unclutter, with its version number, is asking; nothing else is sent.
GitHub's own [privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)
applies to that request.

If a newer version exists, Unclutter says so. It downloads the installer from
GitHub only when you choose **Download and install**, checks that the file
matches the SHA-256 hash GitHub lists for it, and starts it. You can turn the
check off in Settings, under **Check for updates**; **Check now** still checks
once when you ask.

## What Unclutter keeps on your PC

To do its job, Unclutter reads the list of installed apps from the Windows
registry and looks at files, folders, shortcuts and registry keys on your PC.
This information stays on your PC. Unclutter writes only these files, all
under `%LocalAppData%\Unclutter`:

| What | Where | Contents |
| --- | --- | --- |
| Settings | `settings.json` | Your choices in Settings, including the names of apps you protected |
| Logs | `Logs\` | What Unclutter did, such as which app was uninstalled and which paths and registry keys were removed. Paths can include your Windows user name. Logs older than 14 days are deleted automatically. |
| Registry backups | `Backups\` | `.reg` copies of registry keys made before they are removed, so you can restore them |

You can open the log and backup folders from Settings and delete them at any
time. Removing the `%LocalAppData%\Unclutter` folder removes everything
Unclutter has stored.

## Third parties

Unclutter starts each app's own uninstaller when you ask it to. What that
uninstaller does is up to the app's publisher. Unclutter includes the
third-party components listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md),
none of which Unclutter uses to send data.

## Changes and contact

Changes to this policy are recorded in this file's history. Questions can be
asked by opening an issue at <https://github.com/ceyhunkeklik/unclutter/issues>.
