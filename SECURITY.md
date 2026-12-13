# Security Policy

## Supported versions

Unclutter is in early development. Only the latest code on the `main` branch
receives security fixes until the first stable release.

## Reporting a vulnerability

Please **do not** report security vulnerabilities through public issues,
discussions or pull requests.

Report them privately through GitHub's private vulnerability reporting:

1. Go to the repository's **Security** tab.
2. Click **Report a vulnerability**.
3. Describe the issue, the affected version or commit, and the steps to
   reproduce it.

You can expect an initial response within a few days. Once the issue is
confirmed, a fix is prepared and released, and you are credited in the release
notes unless you prefer otherwise.

## Scope

Unclutter removes files and registry entries, and starts an elevated helper
when a task needs administrator rights (see docs/privilege-separation.md), so
reports about any of the following are especially welcome:

- Anything that could delete files or registry entries the user did not
  approve, or that belong to another application or to Windows itself
- Ways to bypass the Recycle Bin or registry backup before removal
- Privilege escalation or code execution through crafted uninstall entries,
  shortcuts or dropped files
- Ways to make the elevated helper run a program or remove an item it should
  refuse, or to talk to it from another process
