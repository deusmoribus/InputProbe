[Русский](README.ru.md) | **English** | [中文](README.zh-CN.md)

# InputProbe

[![CI](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml/badge.svg)](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/deusmoribus/InputProbe?label=release)](https://github.com/deusmoribus/InputProbe/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/deusmoribus/InputProbe/total?label=downloads)](https://github.com/deusmoribus/InputProbe/releases)
[![License: MIT](https://img.shields.io/github/license/deusmoribus/InputProbe)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![No telemetry](https://img.shields.io/badge/telemetry-none-2ea44f)
![Read-only](https://img.shields.io/badge/admin%20rights-not%20needed-2ea44f)

Open-source input device tester for Windows: mouse, keyboard, controller.

**[⬇ Download the latest release](https://github.com/deusmoribus/InputProbe/releases/latest)** — unzip and run `InputProbe.exe`, nothing to install.

## Screenshots

| Mouse Delivery | Mouse Sensor |
|---|---|
| [![Mouse Delivery tab with the step-by-step guide](docs/screenshots/mouse-delivery.png)](docs/screenshots/mouse-delivery.png) | [![Mouse Sensor tab, True DPI test with its guide](docs/screenshots/mouse-sensor.png)](docs/screenshots/mouse-sensor.png) |

<details>
<summary>Controller tab (dark theme)</summary>

![Controller tab with the live stick and trigger view](docs/screenshots/controller.png)

</details>

## What it does

| Tab | What it measures |
|---|---|
| **Mouse Delivery** | How evenly mouse reports reach Windows: report rate, missed slots, delay tail (p99/p99.9), batched reports, stalls. A Delivery score from 1 to 10 that says which part cost the points. A chart of every interval. |
| **Mouse Sensor** | **True DPI** with a ruler and stops, sensor **Acceleration** (slow and fast passes between the same stops), **Tracking & Speed**: straightness, peak speed in m/s, tracking losses. |
| **Clicks** | Button chatter (false double clicks), press lengths, shortest gap, Max CPS — for each of the 5 buttons. |
| **Keyboard** | Key chatter, auto-repeat, Rollover (how many keys register at once), a polling-rate estimate. |
| **Controller** | Delivery via **HID** (the physical device) or **XInput** — including **virtual pads from Steam Input / DS4Windows**. Stick drift at rest, roundness and reach of stick travel, trigger travel, a live stick view — also for DualSense / Switch Pro over HID, without Steam. |
| **History** | Every finished run, saved on this PC. Pick two runs of the same test to see what got better or worse, metric by metric. |
| **System** | Windows settings that matter for input — pointer acceleration and speed, power plan, USB selective suspend, battery, Game Mode, GPU scheduling, Memory Integrity, timer, refresh rate — with where to change each. View only. |
| **Devices** | Every mouse, keyboard and controller with its name, VID:PID, connection type and live report rate, plus a **USB map**: controller → hubs → device. |

Every tab has an expandable step-by-step guide and an explanation of every number. Test and measurement names are in English (as in reviews and forums); explanations follow the interface language.

Every result can be saved as JSON (Mouse Delivery also as CSV with every interval) or copied as a **Markdown report** for a forum or Discord. The Mouse Delivery chart zooms and has a histogram. Interface in **English, Russian and Chinese (Simplified)**, light and **dark theme**, with a sidebar, result tiles and a score ring.

## Principles

- **Read-only.** InputProbe changes nothing in Windows, needs no administrator rights, installs no drivers or services.
- **No network.** There is no network code and no telemetry.
- **No third-party dependencies.** Only .NET and the Windows API; not a single NuGet package.
- **The keyboard is recorded only during a test and only while the InputProbe window is in front** — typing into other programs is never recorded.
- **Writes to disk** only `%AppData%\InputProbe\settings.json` (language, theme), the run history in `%AppData%\InputProbe\history` (can be turned off on the History tab) and files you save yourself. Times are stored in UTC.
- **Honest limits.** The Delivery score does not depend on the rate: a steady 1000 Hz and a steady 8000 Hz both get 10, and the rate is shown separately. Pauses from slow mouse movement are not counted as errors. With too little data the result is marked as unreliable instead of showing a green number.

## How it works

- Raw Input is captured on a dedicated high-priority thread (MMCSS "Games") through a message-only window; every report is stamped with `Stopwatch` (QPC) when it arrives.
- Reports Windows handed over in one batch are marked and left out of the interval statistics.
- The nominal rate is the one you set or the nearest standard rate (125…8000 Hz) from the lower part of the distribution; non-standard rates (Bluetooth) are shown as they are.
- A gap is an interval longer than 1.5 periods while moving fast enough (at least 1 count per slot); otherwise it is a "slow-movement pause".
- Mouse Delivery starts recording only once the movement is continuous (0.2 s), so a nudge while pressing Start is not counted as a gap.
- Sensor tests split the movement into passes at pauses and at turning points; passes that cannot be a measurement (not straight, very different length, the pointer moving to a button) are left out and marked.
- XInput is polled on its own thread; during the Delivery test continuously (one core busy for 10 s).

## Limitations

- Timing is measured on the PC side (when a report reached Windows), not inside the device, and it is not click-to-screen latency.
- Sensor tests depend on your hand and the stops: ±1–2 % is normal accuracy.
- Stick positions come from XInput, or from HID reports for pads without XInput (DualSense, Switch Pro); the HID axis mapping is best effort and shown on screen.
- Stick and trigger thresholds are provisional.

## Releases

Releases are built and published by GitHub Actions from a tag ([release.yml](.github/workflows/release.yml)), not on anyone's PC. Each zip contains `BUILDINFO.txt` with the commit and the workflow run, and `SHA256SUMS.txt` lists the checksums. Every push runs the build and tests ([ci.yml](.github/workflows/ci.yml)).

## Building

Requires the .NET 10 SDK.

```powershell
dotnet build InputProbe.slnx
dotnet tests\InputProbe.Tests\bin\Debug\net10.0-windows\InputProbe.Tests.dll
dotnet publish src\InputProbe.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
```

The resulting `dist\InputProbe.exe` (~0.6 MB) needs the .NET Desktop Runtime 10. For a build without that dependency, replace `--self-contained false` with `--self-contained true` (~70 MB).

`InputProbe.Tests.dll capture-smoke 10` runs the real capture for 10 seconds and prints what arrived (for manual checks).

`InputProbe.exe --preview` shows a synthetic Mouse Delivery result, labelled as such and never saved, to check the layout without a mouse.

## Layout

```
src/InputProbe.Core    capture (Raw Input, XInput, HID), analysis, history, export, RU/EN/ZH texts and guides
src/InputProbe.App     WinForms interface
tests/InputProbe.Tests analysis and Raw Input parsing tests on synthetic data
```

## Community

- Questions and results: [Discussions](https://github.com/deusmoribus/InputProbe/discussions) — Q&A, Show and tell, Ideas.
- Bugs: [issue forms](https://github.com/deusmoribus/InputProbe/issues/new/choose). Security issues: privately, see [SECURITY.md](SECURITY.md).
- Want to help? Read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md).

## License

MIT — see [LICENSE](LICENSE).
