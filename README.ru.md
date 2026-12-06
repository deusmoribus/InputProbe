**Русский** | [English](README.md) | [中文](README.zh-CN.md)

# InputProbe

[![CI](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml/badge.svg)](https://github.com/deusmoribus/InputProbe/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/deusmoribus/InputProbe?label=release)](https://github.com/deusmoribus/InputProbe/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/deusmoribus/InputProbe/total?label=downloads)](https://github.com/deusmoribus/InputProbe/releases)
[![License: MIT](https://img.shields.io/github/license/deusmoribus/InputProbe)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![No telemetry](https://img.shields.io/badge/telemetry-none-2ea44f)
![Read-only](https://img.shields.io/badge/admin%20rights-not%20needed-2ea44f)

Открытый тестер устройств ввода для Windows: мышь, клавиатура, геймпад.

**[⬇ Скачать последнюю версию](https://github.com/deusmoribus/InputProbe/releases/latest)** — распакуйте и запустите `InputProbe.exe`, ничего ставить не нужно.

## Скриншоты

Интерфейс переключается между английским и русским; на скриншотах — английский.

| Mouse Delivery | Mouse Sensor |
|---|---|
| [![Вкладка Mouse Delivery с пошаговой инструкцией](docs/screenshots/mouse-delivery.png)](docs/screenshots/mouse-delivery.png) | [![Вкладка Mouse Sensor, тест True DPI с инструкцией](docs/screenshots/mouse-sensor.png)](docs/screenshots/mouse-sensor.png) |

<details>
<summary>Вкладка Controller (тёмная тема)</summary>

![Вкладка Controller с живым видом стиков и курков](docs/screenshots/controller.png)

</details>

## Что умеет

| Вкладка | Что меряет |
|---|---|
| **Mouse Delivery** | Насколько равномерно отчёты мыши доходят до Windows: частота, пропущенные слоты, хвост задержек (p99/p99.9), отчёты «пачками», замирания. Delivery score 1–10 с объяснением, за что сняты баллы. График каждого интервала. |
| **Mouse Sensor** | **True DPI** по линейке и упорам, **Acceleration** сенсора (медленные и быстрые проходы между одними и теми же упорами), **Tracking & Speed**: прямолинейность, пиковая скорость в м/с, срывы трекинга. |
| **Clicks** | Chatter кнопок (ложные двойные клики), длительность нажатий, минимальная пауза, Max CPS — по каждой из 5 кнопок. |
| **Keyboard** | Chatter клавиш, автоповтор, Rollover (сколько клавиш распознаётся одновременно), оценка Polling rate. |
| **Controller** | Delivery через **HID** (физическое устройство) или **XInput** — в том числе **виртуальные геймпады Steam Input / DS4Windows**. Stick Drift в покое, круглость и полнота хода, ход курков, живой вид стиков — в том числе для DualSense / Switch Pro через HID, без Steam. |
| **History** | Все завершённые замеры на этом ПК. Выберите два замера одного теста — увидите по каждому показателю, что стало лучше или хуже. |
| **System** | Настройки Windows, которые влияют на ввод: ускорение и скорость указателя, схема питания, USB selective suspend, батарея, игровой режим, планирование GPU, целостность памяти, таймер, частота монитора — и где каждую изменить. Только просмотр. |
| **Devices** | Все мыши, клавиатуры и геймпады с именами, VID:PID, типом подключения и частотой отчётов в реальном времени, плюс **карта USB**: контроллер → хабы → устройство. |

На каждой вкладке есть раскрывающаяся пошаговая инструкция и расшифровка всех показателей. Названия тестов и показателей — на английском (как в обзорах и на форумах), объяснения — на выбранном языке.

Результат любого теста сохраняется в JSON (для Mouse Delivery — ещё и CSV со всеми интервалами) или копируется **отчётом в Markdown** для форума или Discord. График Mouse Delivery приближается и дополнен гистограммой. Интерфейс на **русском, английском и китайском (упрощённом)**, светлая и **тёмная тема**, боковое меню, плитки показателей и кольцо оценки.

## Принципы

- **Только чтение.** InputProbe ничего не меняет в Windows, не требует прав администратора, не ставит драйверы и службы.
- **Без сети.** В программе нет сетевого кода и телеметрии.
- **Без чужих зависимостей.** Только .NET и Windows API; ни одного NuGet-пакета.
- **Клавиатура записывается только во время теста и только когда окно InputProbe активно** — ввод в другие программы не попадает в запись.
- **Пишет на диск** только `%AppData%\InputProbe\settings.json` (язык, тема), историю замеров в `%AppData%\InputProbe\history` (выключается на вкладке History) и файлы, которые вы сами сохранили. Время хранится в UTC.
- **Честные границы.** Delivery score не зависит от частоты: ровные 1000 Гц и ровные 8000 Гц обе получают 10, а частота показывается отдельно. Паузы от медленного движения мыши не считаются ошибкой. Если данных мало — результат помечается как недостоверный, а не показывает зелёную цифру.

## Как это работает

- Захват Raw Input на отдельном потоке с высоким приоритетом (MMCSS «Games») через message-only окно; каждый отчёт получает метку `Stopwatch` (QPC) в момент получения.
- Отчёты, которые Windows отдала одной пачкой, помечаются и не участвуют в расчёте интервалов.
- Номинальная частота — заданная вами или ближайшая стандартная (125…8000 Гц) по нижней части распределения; нестандартные частоты (Bluetooth) показываются как есть.
- Пропуск = интервал > 1,5 периода при достаточно быстром движении (хотя бы 1 отсчёт на слот); иначе это «пауза от медленного движения».
- Запись Mouse Delivery начинается, только когда движение стало непрерывным (0,2 с), — случайный сдвиг при нажатии «Старт» не считается пропуском.
- Тесты сенсора делят движение на проходы по паузам и по разворотам; проходы, которые не могут быть замером (не прямые, сильно другой длины, путь курсора к кнопке), отбрасываются с пометкой.
- XInput опрашивается в отдельном потоке; во время теста Delivery — непрерывно (занимает одно ядро на 10 с).

## Ограничения

- Время меряется на стороне ПК (когда отчёт пришёл в Windows), а не внутри устройства, и это не задержка «клик → экран».
- Тесты сенсора зависят от руки и упоров: ±1–2 % — нормальная точность.
- Положение стиков читается через XInput, а у геймпадов без XInput (DualSense, Switch Pro) — из HID-отчётов; сопоставление осей HID — best effort и показывается на экране.
- Пороги для стиков и курков — предварительные.

## Релизы

Релизы собирает и публикует GitHub Actions из тега ([release.yml](.github/workflows/release.yml)), а не чей-то компьютер. В каждом zip есть `BUILDINFO.txt` с коммитом и ссылкой на запуск сборки, а `SHA256SUMS.txt` содержит контрольные суммы. Каждый push проходит сборку и тесты ([ci.yml](.github/workflows/ci.yml)).

## Сборка

Нужен .NET 10 SDK.

```powershell
dotnet build InputProbe.slnx
dotnet tests\InputProbe.Tests\bin\Debug\net10.0-windows\InputProbe.Tests.dll
dotnet publish src\InputProbe.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
```

Готовый `dist\InputProbe.exe` (~0,6 МБ) требует установленный .NET Desktop Runtime 10. Для версии без зависимостей замените `--self-contained false` на `--self-contained true` (~70 МБ).

`InputProbe.Tests.dll capture-smoke 10` — 10 секунд реального захвата с выводом того, что пришло (для ручной проверки).

`InputProbe.exe --preview` показывает на Mouse Delivery пример результата на синтетических данных (с пометкой, не сохраняется) — чтобы проверить вёрстку без мыши.

## Структура

```
src/InputProbe.Core    захват (Raw Input, XInput, HID), анализ, история, экспорт, тексты и справка RU/EN/ZH
src/InputProbe.App     интерфейс WinForms
tests/InputProbe.Tests тесты анализа и разбора Raw Input на синтетических данных
```

## Сообщество

- Вопросы и результаты замеров: [Discussions](https://github.com/deusmoribus/InputProbe/discussions) — Q&A, Show and tell, Ideas. Можно по-русски.
- Баги: [формы issues](https://github.com/deusmoribus/InputProbe/issues/new/choose). Уязвимости — приватно, см. [SECURITY.md](SECURITY.md).
- Хотите помочь? [CONTRIBUTING.md](CONTRIBUTING.md) и [Code of Conduct](CODE_OF_CONDUCT.md).

## Лицензия

MIT — см. [LICENSE](LICENSE).
