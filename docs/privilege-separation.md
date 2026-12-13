# Privilege separation

Unclutter used to ask for administrator rights every time it started, because some of its work needs them. Now
the app runs with the user's normal rights. A small elevated helper starts only when a task needs administrator
rights, and only after the user agrees in the Windows UAC prompt. This note describes how that works and why it
is safe.

## Goals

- The window, the app list, scanning and settings run without administrator rights.
- Only the tasks that need administrator rights are elevated, and only after a UAC prompt.
- The elevated helper can only do what Unclutter itself does: run the uninstaller that an app registered for all
  users, and remove leftovers that the safety rules allow. It never runs a command or path it was sent.
- No new dependencies, no service, nothing installed. The same design works for the portable zip, the MSI and a
  future MSIX package.

## What needs administrator rights

| Task | Needs administrator rights? |
| --- | --- |
| Reading installed apps (HKLM, HKCU, app packages) | No |
| Scanning for leftovers | No. A few protected folders cannot be read; their leftovers are not offered |
| Uninstalling an app installed for the current user (HKCU) | No |
| Removing an app package (Microsoft Store app) | No |
| Uninstalling an app installed for all users (HKLM) | **Yes** |
| Removing leftovers outside the user's profile, such as Program Files or ProgramData | **Yes** |
| Removing HKLM registry keys | **Yes** |
| Removing leftovers in the user's profile and HKCU | No |

## Design

### One program, two roles

The helper is the same `Unclutter.exe`, started with `--elevated-helper <pipe name> <app process id>`. In that
mode it opens no window and loads no XAML. A second program would need its own runtime files in the portable
folder and in a package. Using the same program also means the helper and the window always have the same version.

The window starts the helper with `ShellExecute` and the `runas` verb, so Windows shows the UAC prompt. The helper
starts the first time an elevated task is needed and keeps running until the window closes, so the user sees one
UAC prompt per session at most. If the window is already elevated, because the user started it as administrator,
it does the work itself and starts no helper.

### The pipe

- **Who creates the pipe:** the window creates a named pipe with a random name (`Unclutter.Helper.<GUID>`) before
  it starts the helper. It allows one instance only (`FirstPipeInstance`), so no other process can create the pipe
  first or open a second instance.
- **Who may open it:**
  - The pipe's access list allows the current user and the Administrators group, and refuses network logons.
  - In a non-elevated process, Administrators is a deny-only group, so only elevated processes get access through
    it. The Administrators entry is there for a standard user who types an administrator's password in the UAC
    prompt; that helper runs as the administrator.
- **Checks on both ends:**
  - The window accepts a connection only from the process it started: it compares
    `GetNamedPipeClientProcessId` with the id of the helper it started.
  - The helper talks only to the process that started it: it compares `GetNamedPipeServerProcessId` with the
    process id on its command line, and checks that the program path of that process is its own.
- **When the helper exits:** it exits when the pipe closes or when the window's process exits.

### Messages

Messages are JSON, sent as length-prefixed frames of at most 4 MB. Each message has a fixed type, and a message of
an unknown type, or one that does not parse, ends the session. There are three requests:

| Request | What the helper does |
| --- | --- |
| `Uninstall(appId, settings)` | It reads the installed apps from the registry itself and looks up `appId`. It refuses the request unless the app is a desktop app installed for all users (HKLM) that is not protected. It then builds the uninstall command itself, from the HKLM entry, and runs it in a job object as before. The window never sends a command line. |
| `Clean(items, settings)` | It removes only items that need administrator rights: HKLM keys, and files and folders outside the user's profile. It refuses an item inside, or holding, the folder of an app that is still installed. It applies the usual cleanup rules again: shared and system folders and protected registry keys are refused, files go to the Recycle Bin, and registry keys are backed up as `.reg` files. |
| `Cancel(requestId)` | It stops waiting for an uninstaller, as the window does today. |

`settings` carries only the user's choices that change how the work is done: quiet uninstall, Recycle Bin, registry
backup, and the user's protected apps. The built-in protection rules apply in the helper whatever it is sent.

HKCU apps are never uninstalled by the helper. Any program of the user can write an HKCU uninstall entry, so
running one elevated would let that program run code with administrator rights.

### Results and errors

The helper returns the same `UninstallResult` and `CleanupResult` that the engine returns today, so the screens do
not change. If the user says no in the UAC prompt, the uninstall ends as `ElevationDeclined` and the leftovers that
needed it fail with `ElevationDeclined`. The app says that administrator permission was not given. The helper
writes its own log, `helper-*.log`, in the usual log folder.

## Limits

- **An administrator's password typed by a standard user:** the helper then runs as the administrator. HKLM work
  is the same, but the Recycle Bin and the `.reg` backups belong to the administrator's profile. This case is rare,
  and the files can still be restored.
- **Closing an elevated program:** if an app's program runs elevated, the window cannot close it before the
  uninstall; the user is told, as when closing fails today. This can move to the helper later.
- **Folders the user cannot read:** scanning runs without administrator rights, so leftovers in folders the user
  cannot read are not found. This is the safer side.

## Packaging

The manifest asks for `asInvoker`. The portable zip and the MSI need no other change. An MSIX package can start
the same program elevated with `runas`, so the helper works there too; Store rules allow that for a full-trust
desktop app.
