# Security Policy

## Supported versions

Only the [latest release](https://github.com/deusmoribus/InputProbe/releases/latest) gets fixes. Please update before reporting.

## What InputProbe does and does not do

Useful context for judging an issue:

- It runs without administrator rights and never changes Windows settings.
- It has no network code: it doesn't connect anywhere, check for updates or send telemetry.
- It reads input through Raw Input, HID and XInput. The keyboard is recorded only during a keyboard test and only while the InputProbe window is in front.
- It writes only `%AppData%\InputProbe\settings.json`, the run history in `%AppData%\InputProbe\history`, and files you save yourself. In portable mode (a file named `portable` next to the exe) both go to `InputProbe-data` next to the exe instead.
- Import reads a result file into History; the file is parsed as data with a size limit, nothing in it is run or followed.
- Release files are built by GitHub Actions from a tag; `BUILDINFO.txt` names the commit and `SHA256SUMS.txt` the checksums.

Anything that breaks one of these points is a security issue — for example, recording keys typed into other programs, or a file reaching the network.

## Reporting a vulnerability

**Please don't open a public issue.** Use GitHub's private reporting instead:

1. Go to the repository's **Security** tab.
2. Click **Report a vulnerability**.
3. Describe the issue, the version, and how to reproduce it.

You'll get an answer in the advisory thread. Once a fix is released, the advisory is published with credit to you, unless you prefer to stay anonymous.

## Verifying a download

Compare the file's SHA-256 with `SHA256SUMS.txt` from the same release:

```powershell
Get-FileHash .\InputProbe-vX.Y.Z-win-x64.zip -Algorithm SHA256
```

The files are not code-signed, so Windows SmartScreen may warn on first start.
