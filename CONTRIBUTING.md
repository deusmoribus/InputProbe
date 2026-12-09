# Contributing to InputProbe

Thank you for helping! Results from hardware the maintainer doesn't own are just as valuable as code. You can write in English, Russian or Chinese.

## Ways to help

- **Share a measurement** of your mouse, keyboard or controller in [Discussions → Show and tell](https://github.com/deusmoribus/InputProbe/discussions/categories/show-and-tell). The **Report** button copies a ready-made Markdown report.
- **Report a bug** with the [bug report form](https://github.com/deusmoribus/InputProbe/issues/new?template=bug_report.yml).
- **Suggest an idea** in [Discussions → Ideas](https://github.com/deusmoribus/InputProbe/discussions/categories/ideas) first, so it can be talked through before anyone writes code.
- **Improve a translation** (Russian, Chinese) or the in-app guides.
- **Send a pull request** for a bug fix or an agreed idea.

## Principles a change must keep

These are what the project promises its users, so pull requests that break them won't be merged:

- **Read-only.** InputProbe never changes Windows settings, needs no administrator rights and installs nothing.
- **No network.** No network code, no telemetry, no update checks.
- **No third-party dependencies.** Only .NET and the Windows API.
- **Honest results.** Don't show a number the data can't support; label estimates and limits clearly.
- **Privacy.** Exports and reports contain no user name, computer name or device path; times are stored in UTC.

## Building and testing

You need the .NET 10 SDK (the version is pinned in `global.json`).

```powershell
dotnet build InputProbe.slnx
dotnet tests\InputProbe.Tests\bin\Debug\net10.0-windows\InputProbe.Tests.dll
```

- The tests use synthetic data, so they run without any device. Add a test for every analysis change.
- `InputProbe.exe --preview` shows a synthetic Mouse Delivery result to check the layout without a mouse.
- `InputProbe.exe --selftest log.txt` opens every page in both themes and all languages and exits 0 or 1 — CI and the release workflow run it on every build.
- `InputProbe.Tests.dll capture-smoke 10` prints what the real capture receives for 10 seconds.
- `InputProbe.Tests.dll delivery-csv FILE` re-analyzes a Delivery CSV export with the current code, to check an analysis change against real runs.

## Code layout

```
src/InputProbe.Core    capture (Raw Input, XInput, HID), analysis, history, export, texts and guides
src/InputProbe.App     WinForms interface (pages, theme, controls)
tests/InputProbe.Tests tests on synthetic data
```

## Texts and translations

- Every user-visible text lives in `src/InputProbe.Core/Localization` (`L.cs`, `L.More.cs`, `Help.cs` for Russian/English, `L.Zh.cs` and `L.ZhHelp.cs` for Chinese).
- Test and measurement names (Delivery score, True DPI, Chatter…) stay English in every language.
- Placeholders such as `{0}` or `{1:0.0}` must be identical in every language — a test checks this, as well as the markup of the guides (`## `, `1. `, `• Term — `).

## Pull requests

1. Keep each pull request to one change, and describe what you measured or tested.
2. `dotnet build` must have no warnings and all tests must pass (CI checks this).
3. Screenshots of UI changes help — please crop them to the InputProbe window.
4. Don't commit build output (`bin`, `obj`, `dist`) or personal data.

By contributing you agree that your work is released under the project's [MIT License](LICENSE), and you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).
