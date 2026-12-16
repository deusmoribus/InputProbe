[Русский](README.ru.md) | [English](README.md) | **中文**

# InputProbe

[![CI](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml/badge.svg)](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/deusmoribus/InputProbe?label=release)](https://github.com/deusmoribus/InputProbe/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/deusmoribus/InputProbe/total?label=downloads)](https://github.com/deusmoribus/InputProbe/releases)
[![License: MIT](https://img.shields.io/github/license/deusmoribus/InputProbe)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![No telemetry](https://img.shields.io/badge/telemetry-none-2ea44f)
![Read-only](https://img.shields.io/badge/admin%20rights-not%20needed-2ea44f)

开源的 Windows 输入设备测试工具：鼠标、键盘、手柄。

**[⬇ 下载最新版本](https://github.com/deusmoribus/InputProbe/releases/latest)** — 解压后运行 `InputProbe.exe`，无需安装。

<details>
<summary>Windows SmartScreen 对文件发出警告 — 原因及如何校验</summary>

exe 没有代码签名，因此首次启动时 SmartScreen 会显示「Windows 已保护你的电脑」（**更多信息 → 仍要运行**）。要确认文件就是 GitHub 构建的那个：

```powershell
certutil -hashfile InputProbe-vX.Y.Z-win-x64.zip SHA256
```

结果必须与同一版本 `SHA256SUMS.txt` 中的那一行一致 — GitHub 也会在发布页面上显示每个文件的 sha256。压缩包中的 `BUILDINFO.txt` 写明了构建它的提交和 GitHub Actions 运行。

</details>

**用途**

- 1000/4000/8000 Hz 的鼠标或接收器真的送达了每一个报告吗？还是 USB 接口、集线器或电脑丢失、延迟了它们？
- 双击是微动磨损吗？滚轮会往回跳吗？
- 传感器的真实 DPI 是多少，有没有加速、追踪丢失或直线修正？
- 手柄摇杆会漂移吗，行程是否完整、圆润，按键会抖动吗？

## 截图

| Mouse Delivery（中文界面） | 键盘图 |
|---|---|
| [![Mouse Delivery 结果（中文界面）：评分圆环、各项数值和间隔图，橙色为晚到的报告](docs/screenshots/mouse-delivery-zh.png)](docs/screenshots/mouse-delivery-zh.png) | [![Keyboard 页面的键盘图：蓝色为当前按住，绿色为测试中按过](docs/screenshots/keyboard-map.png)](docs/screenshots/keyboard-map.png) |
| **Mouse Sensor** | **Controller** |
| [![Mouse Sensor 页面，True DPI 测试](docs/screenshots/mouse-sensor.png)](docs/screenshots/mouse-sensor.png) | [![Controller 页面，摇杆和扳机的实时视图](docs/screenshots/controller.png)](docs/screenshots/controller.png) |

## 功能

| 页面 | 测量内容 |
|---|---|
| **Mouse Delivery** | 鼠标报告到达 Windows 的均匀程度：报告频率、丢失的报告槽、只是**晚到**的报告（Delayed，没有丢失）、延迟尾部（p99/p99.9）、成批到达的报告、停顿。1 到 10 的 Delivery score，并说明扣分原因。每个间隔的图表（光标悬停可查看时间和长度）和直方图；鼠标经过 USB 集线器时给出提示。**PC pauses**：间断期间电脑本身是否停顿 — 可以判断是鼠标还是电脑的问题。**重复 ×3** 并显示差值。**Wake-up**：（无线）鼠标静止后如何恢复报告。 |
| **Mouse Sensor** | 用尺子和挡块测量 **True DPI**（按鼠标型号记住），传感器 **Acceleration**（在相同挡块之间慢速和快速移动），**Tracking & Speed**：直线度、以 m/s 表示的最高速度、追踪丢失、**angle snapping**。 |
| **Clicks** | 按键 Chatter（误双击）、按下时长、最短间隔、Max CPS — 5 个按键分别统计 — 以及**滚轮**：格数和 **Wheel reversals**（磨损的编码器往回跳）。 |
| **Keyboard** | 按键 Chatter、自动重复、Rollover（同时能识别多少个键）、Polling rate 估计，以及实时**键盘图**。切换到其他窗口时测试自动停止；说明磁轴键盘的 Rapid Trigger 何时看起来像抖动。 |
| **Controller** | 通过 **HID**（实体设备）或 **XInput**（包括 **Steam Input / DS4Windows 的虚拟手柄**）测量 Delivery。静止时的摇杆漂移（以及死区是否把它隐藏）、摇杆行程的圆度和范围（能识别**方形输出**）、扳机行程和步数、**按键抖动**、摇杆实时视图 — DualSense / Switch Pro 通过 HID 也可以，无需 Steam。 |
| **History** | 本机上所有已完成的测试。选择同一测试的两条记录，逐项查看哪些变好了、哪些变差了，并复制为 **A vs B** Markdown 表格。**导入**别人分享的 JSON，把自己的设备与之比较。 |
| **System** | 影响输入的 Windows 设置 — 指针加速和速度、电源计划、USB 选择性暂停、电池、游戏模式、GPU 调度、内存完整性、计时器、刷新率 — 并说明在哪里修改。仅查看。**Copy diagnostics** 会把这些连同每个设备的 USB 连接一起复制 — 只有名称，没有序列号。 |
| **Devices** | 所有鼠标、键盘和手柄的名称、VID:PID、连接方式和实时报告频率，以及 **USB map**：控制器 → 集线器 → 设备。 |

每个页面都有可展开的分步说明和每项数值的解释。测试和指标名称使用英文（与评测和论坛一致），说明文字跟随界面语言。整个窗口都可以用键盘操作 — Ctrl+1…Ctrl+8 打开各页面，菜单支持方向键、Home 和 End — 自绘控件（菜单、结果卡片、评分、图表、键盘图）都为屏幕阅读器提供了名称。

每个结果都可以保存为 JSON（Mouse Delivery 还可保存包含每个间隔的 CSV），或复制为 **Markdown 报告** 发到论坛或 Discord。界面支持 **英文、俄文和简体中文**，浅色和 **深色主题**，带侧边导航、结果卡片和评分圆环。

## 原则

- **只读。** InputProbe 不更改任何 Windows 设置，不需要管理员权限，不安装驱动或服务。
- **不联网。** 没有任何网络代码，也没有遥测。
- **没有第三方依赖。** 只使用 .NET 和 Windows API；没有任何 NuGet 包。
- **只在测试期间、且只在 InputProbe 窗口处于前台时记录键盘** — 在其他程序中的输入永远不会被记录。
- **只写入** `%AppData%\InputProbe\settings.json`（语言、主题、History 和说明的开关、按鼠标型号（VID:PID）记住的 True DPI — 不含名称和序列号）、`%AppData%\InputProbe\history` 中的测试记录（可在 History 页面关闭）以及您自己保存的文件。**便携模式：** 在 `InputProbe.exe` 旁边放一个名为 `portable` 的文件，两者都会保存在程序旁边的 `InputProbe-data` 文件夹中，删除该文件夹后电脑上不留任何痕迹。时间以 UTC 存储。
- **诚实的边界。** Delivery score 与频率无关：稳定的 1000 Hz 和稳定的 8000 Hz 都能得 10 分，频率单独显示。慢速移动造成的停顿不算错误。数据太少时，结果会被标记为不可靠，而不是显示一个绿色数字。

## 工作原理

- 在独立的高优先级线程（MMCSS「Games」）上通过仅消息窗口采集 Raw Input；每个报告在到达时打上 `Stopwatch`（QPC）时间戳。
- Windows 一次性交出的报告会被标记，不参与间隔统计。
- 标称频率为您设置的值，或根据分布下部最接近的标准值（125…8000 Hz）；非标准频率（蓝牙）按实际显示。
- 间断 = 移动足够快（每个槽至少 1 个计数）时长于 1.5 个周期的间隔；否则视为「慢速移动停顿」。如果之后的报告追上了时隙节拍，说明没有丢失，该间隔记为 **Delayed**。
- Mouse Delivery 只在移动连续 0.2 秒后才开始记录，因此点击「开始」时的轻微挪动不会被算作间断。
- 传感器测试按停顿和折返点把移动分成若干次；不可能是测量的移动（不是直线、长度相差很大、光标移向按钮）会被排除并标记。
- XInput 在独立线程上轮询；Delivery 测试期间持续轮询（10 秒内占用一个 CPU 核心）。

## 局限

- 时间在电脑端测量（报告到达 Windows 的时间），不是设备内部的时间，也不是「点击 → 屏幕」的延迟。
- 传感器测试取决于您的手和挡块：±1–2% 属于正常精度。
- 摇杆位置通过 XInput 读取，没有 XInput 的手柄（DualSense、Switch Pro）则从 HID 报告中读取；HID 轴的对应关系为尽力而为，并显示在屏幕上。
- 摇杆和扳机的阈值为暂定值。

## 发布

发布版本由 GitHub Actions 根据标签自动构建和发布（[release.yml](.github/workflows/release.yml)），不在任何人的电脑上构建。每个 zip 中都有 `BUILDINFO.txt`，写明提交和构建运行，`SHA256SUMS.txt` 列出校验和。每次推送都会运行构建和测试（[ci.yml](.github/workflows/ci.yml)）。

## 构建

需要 .NET 10 SDK（版本由 `global.json` 固定）。

```powershell
dotnet build InputProbe.slnx
dotnet tests\InputProbe.Tests\bin\Debug\net10.0-windows\InputProbe.Tests.dll
dotnet publish src\InputProbe.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
```

生成的 `dist\InputProbe.exe`（约 0.6 MB）需要 .NET Desktop Runtime 10。如需不依赖运行时的版本，把 `--self-contained false` 改为 `--self-contained true`（约 70 MB）。

`InputProbe.exe --preview` 会在 Mouse Delivery 页面显示一个基于合成数据的示例结果（有标注，不会保存），用于在没有鼠标的情况下检查界面布局。

## 目录结构

```
src/InputProbe.Core    采集（Raw Input、XInput、HID）、分析、历史、导出、俄/英/中文本和说明
src/InputProbe.App     WinForms 界面
tests/InputProbe.Tests 基于合成数据的分析和 Raw Input 解析测试
```

## 社区

- 提问和分享测试结果：[Discussions](https://github.com/deusmoribus/InputProbe/discussions) — Q&A、Show and tell、Ideas，可以用中文。
- 报告问题：[Issue 表单](https://github.com/deusmoribus/InputProbe/issues/new/choose)。安全漏洞请私下报告，见 [SECURITY.md](SECURITY.md)。
- 想参与贡献？请阅读 [CONTRIBUTING.md](CONTRIBUTING.md) 和 [Code of Conduct](CODE_OF_CONDUCT.md)。

## 许可证

MIT — 见 [LICENSE](LICENSE)。
