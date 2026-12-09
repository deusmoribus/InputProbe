namespace InputProbe.Core.Localization;

/// <summary>Texts for History, System, the USB map, reports, themes and charts (added in 0.2).</summary>
public static partial class L
{
    private static readonly Dictionary<string, (string Ru, string En)> More = new()
    {
        ["tab.history"] = ("History", "History"),
        ["tab.system"] = ("System", "System"),

        // ---------- theme ----------
        ["app.theme"] = ("Тема:", "Theme:"),
        ["theme.system"] = ("Как в Windows", "As Windows"),
        ["theme.light"] = ("Светлая", "Light"),
        ["theme.dark"] = ("Тёмная", "Dark"),

        // ---------- report / history on pages ----------
        ["ui.report"] = ("Report", "Report"),
        ["ui.report.tip"] = ("Скопировать отчёт в Markdown — для форума или Discord", "Copy a Markdown report — for a forum or Discord"),
        ["ui.report.copied"] = ("Отчёт в Markdown скопирован в буфер обмена.", "Markdown report copied to the clipboard."),
        ["ui.history.saved"] = ("Сохранено в History.", "Saved to History."),

        // ---------- history page ----------
        ["hist.enabled"] = ("Сохранять замеры в History (только на этом ПК)", "Keep runs in History (on this PC only)"),
        ["hist.col.when"] = ("When", "When"),
        ["hist.col.test"] = ("Test", "Test"),
        ["hist.col.device"] = ("Device", "Device"),
        ["hist.col.result"] = ("Result", "Result"),
        ["hist.compare"] = ("Compare", "Compare"),
        ["hist.delete"] = ("Удалить", "Delete"),
        ["hist.clear"] = ("Очистить всё", "Clear all"),
        ["hist.folder"] = ("Открыть папку", "Open folder"),
        ["hist.clear.confirm"] = ("Удалить все {0} сохранённых замеров? Это нельзя отменить.", "Delete all {0} saved runs? This cannot be undone."),
        ["hist.delete.confirm"] = ("Удалить выбранные замеры ({0})? Это нельзя отменить.", "Delete the selected runs ({0})? This cannot be undone."),
        ["hist.pick"] = ("Выберите один замер, чтобы увидеть его показатели, или два (Ctrl+клик), чтобы сравнить их.", "Select one run to see its numbers, or two (Ctrl+click) to compare them."),
        ["hist.empty"] = ("Пока пусто. Каждый завершённый тест сохраняется сюда автоматически.", "Empty so far. Every finished test is saved here automatically."),
        ["hist.off"] = ("История выключена — новые замеры не сохраняются.", "History is off — new runs are not saved."),
        ["hist.col.metric"] = ("Metric", "Metric"),
        ["hist.col.a"] = ("A (раньше)", "A (earlier)"),
        ["hist.col.b"] = ("B (позже)", "B (later)"),
        ["hist.col.delta"] = ("Δ", "Δ"),
        ["hist.col.verdict"] = ("B vs A", "B vs A"),
        ["hist.better"] = ("лучше", "better"),
        ["hist.worse"] = ("хуже", "worse"),
        ["hist.same"] = ("так же", "same"),
        ["hist.difftest"] = ("Это разные тесты — сравнивать их нельзя. Выберите два замера одного теста.", "These are different tests and cannot be compared. Pick two runs of the same test."),
        ["hist.diffdevice"] = ("Это разные устройства — сравнение только для справки.", "These are different devices — the comparison is for reference only."),
        ["hist.summary"] = ("Лучше: {0} · хуже: {1} · так же: {2}. Разница меньше 0,5% считается «так же».", "Better: {0} · worse: {1} · same: {2}. Differences under 0.5% count as the same."),

        // ---------- system page ----------
        ["sys.refresh"] = ("Проверить снова", "Check again"),
        ["sys.note"] = ("InputProbe только показывает эти настройки и ничего не меняет. Где их изменить — написано под каждой.", "InputProbe only shows these settings and changes nothing. Where to change each one is written under it."),
        ["sys.how"] = ("Где изменить: ", "Where to change: "),
        ["sys.pointer-precision.name"] = ("Enhance pointer precision", "Enhance pointer precision"),
        ["sys.pointer-precision.what"] = ("Ускорение указателя Windows: курсор уходит дальше при быстром движении. Игры с raw input его не видят, но в меню, браузере и играх без raw input мышечная память страдает. Замеры InputProbe не затрагивает.", "Windows pointer acceleration: the pointer travels further when you move fast. Games with raw input ignore it, but menus, the browser and games without raw input suffer. InputProbe's measurements are not affected."),
        ["sys.pointer-precision.how"] = ("Параметры → Bluetooth и устройства → Мышь → Дополнительные параметры мыши → Параметры указателя.", "Settings → Bluetooth & devices → Mouse → Additional mouse settings → Pointer Options."),
        ["sys.pointer-speed.name"] = ("Pointer speed", "Pointer speed"),
        ["sys.pointer-speed.what"] = ("Скорость указателя Windows. 10 из 20 — это 1:1, без пропуска и умножения отсчётов. Другие значения меняют курсор, но не raw input в играх.", "Windows pointer speed. 10 of 20 is 1:1, counts are neither skipped nor multiplied. Other values change the pointer, not raw input in games."),
        ["sys.pointer-speed.how"] = ("Параметры → Bluetooth и устройства → Мышь → Скорость указателя мыши.", "Settings → Bluetooth & devices → Mouse → Mouse pointer speed."),
        ["sys.battery.name"] = ("Power source", "Power source"),
        ["sys.battery.what"] = ("На батарее ноутбук сильнее экономит энергию, в том числе на USB и процессоре. Для замеров подключите зарядку.", "On battery a laptop saves more power, including on USB and the CPU. Plug in the charger for measurements."),
        ["sys.battery.how"] = ("Подключите зарядное устройство.", "Plug in the charger."),
        ["sys.power-plan.name"] = ("Power plan", "Power plan"),
        ["sys.power-plan.what"] = ("Активная схема питания. «Экономия энергии» может замедлять процессор и USB; «Сбалансированная» обычно нормальна; «Высокая производительность» — самая стабильная для замеров.", "The active power plan. Power saver can slow the CPU and USB; Balanced is usually fine; High performance is the most stable for measurements."),
        ["sys.power-plan.how"] = ("Панель управления → Электропитание (или powercfg.cpl).", "Control Panel → Power Options (or powercfg.cpl)."),
        ["sys.usb-suspend.name"] = ("USB selective suspend", "USB selective suspend"),
        ["sys.usb-suspend.what"] = ("Windows может усыплять простаивающие USB-устройства. Устройства ввода обычно не засыпают, пока ими пользуются; опубликованных замеров влияния на задержку нет. Если приёмник иногда «просыпается» с рывком — попробуйте выключить и сравните в History.", "Windows may suspend idle USB devices. Input devices usually do not sleep while used; there are no published measurements of an effect on latency. If a receiver sometimes wakes up with a hitch, try turning it off and compare in History."),
        ["sys.usb-suspend.how"] = ("Электропитание → Изменить параметры схемы → Изменить дополнительные параметры → Параметры USB.", "Power Options → Change plan settings → Change advanced power settings → USB settings."),
        ["sys.game-mode.name"] = ("Game Mode", "Game Mode"),
        ["sys.game-mode.what"] = ("Игровой режим Windows отдаёт приоритет активной игре. На ровность мыши напрямую не влияет.", "Windows Game Mode prioritises the game in front. It does not affect mouse steadiness directly."),
        ["sys.game-mode.how"] = ("Параметры → Игры → Игровой режим.", "Settings → Gaming → Game Mode."),
        ["sys.gpu-scheduling.name"] = ("Hardware-accelerated GPU scheduling", "Hardware-accelerated GPU scheduling"),
        ["sys.gpu-scheduling.what"] = ("Планирование GPU силами видеокарты. Влияет на задержку кадра, а не на доставку отчётов мыши. «Default» — значение не задано, решает драйвер.", "GPU scheduling by the graphics card. Affects frame latency, not mouse report delivery. \"Default\" means not set; the driver decides."),
        ["sys.gpu-scheduling.how"] = ("Параметры → Система → Дисплей → Графика → Изменить параметры графики по умолчанию.", "Settings → System → Display → Graphics → Change default graphics settings."),
        ["sys.memory-integrity.name"] = ("Memory Integrity", "Memory Integrity"),
        ["sys.memory-integrity.what"] = ("Защита ядра (HVCI). Немного нагружает систему, но это защита от вредоносных драйверов. Выключать ради игр советовать не будем — решать вам.", "Core isolation (HVCI). Costs a little performance but protects against malicious drivers. We do not recommend turning it off for games — your call."),
        ["sys.memory-integrity.how"] = ("Безопасность Windows → Безопасность устройства → Изоляция ядра.", "Windows Security → Device security → Core isolation."),
        ["sys.timer.name"] = ("Timer resolution", "Timer resolution"),
        ["sys.timer.what"] = ("Текущий шаг системного таймера. Игры и плееры сами просят 1 мс или 0,5 мс, когда им нужно. На доставку отчётов мыши не влияет.", "The current system timer step. Games and players request 1 ms or 0.5 ms themselves when they need it. Does not affect mouse report delivery."),
        ["sys.timer.how"] = ("Меняется программами автоматически; вручную менять не нужно.", "Changed by programs automatically; no need to change it by hand."),
        ["sys.refresh-rate.name"] = ("Display refresh rate", "Display refresh rate"),
        ["sys.refresh-rate.what"] = ("Частота основного монитора. Если монитор умеет больше — проверьте, что она включена: частые «60 Гц по ошибке».", "The main display's refresh rate. If the monitor can do more, check it is enabled: \"60 Hz by mistake\" is common."),
        ["sys.refresh-rate.how"] = ("Параметры → Система → Дисплей → Расширенные параметры дисплея → Частота обновления.", "Settings → System → Display → Advanced display → Refresh rate."),

        // ---------- usb map ----------
        ["usb.title"] = ("USB map", "USB map"),
        ["usb.path.direct"] = ("{0} → {1}: напрямую к контроллеру", "{0} → {1}: directly on the controller"),
        ["usb.path.hubs"] = ("{0} → {1}: через {2} хаб(а) — передняя панель, монитор или USB-хаб", "{0} → {1}: through {2} hub(s) — front panel, monitor or a USB hub"),
        ["usb.none"] = ("USB-устройства ввода не найдены (Bluetooth и виртуальные устройства на карте не показываются).", "No USB input devices found (Bluetooth and virtual devices are not on the map)."),

        // ---------- chart ----------
        ["dl.hist"] = ("Histogram: сколько интервалов какой длины (в периодах). У ровной мыши — один узкий столбик на 1,0.", "Histogram: how many intervals of each length (in periods). A steady mouse has one narrow bar at 1.0."),
        ["dl.zoom"] = ("Колесо мыши — приблизить, перетаскивание — сдвинуть, двойной клик — сбросить. Красная линия — Longest gap.", "Mouse wheel zooms, dragging pans, double-click resets. The red line marks the longest gap."),

        // ---------- controller via HID ----------
        ["gp.hid.sticks"] = ("Стики и курки этого HID-геймпада читаются из его отчётов (best effort): {0}.", "This HID pad's sticks and triggers are read from its reports (best effort): {0}."),
        ["gp.hid.nosticks"] = ("У этого HID-устройства не нашлось осей стиков — доступен только тайминг (Delivery).", "No stick axes found on this HID device — timing (Delivery) only."),

        // ---------- help ----------
        ["help.history.sum"] = (
            "History — все завершённые замеры на этом ПК. Выберите два одного теста — увидите, что стало лучше, а что хуже.",
            "History — every finished run on this PC. Pick two of the same test to see what got better and what got worse."),
        ["help.history.body"] = (
"""
## Как пользоваться
1. Сделайте замер как обычно — он сохранится сюда сам (если включено «Сохранять замеры в History»).
2. Поменяйте одну вещь: порт USB, polling rate, место приёмника, коврик, настройку Windows.
3. Сделайте такой же замер ещё раз.
4. Выберите оба замера (Ctrl+клик) и нажмите Compare.
5. Для уверенности повторите пару раз: один прогон — подсказка, а не доказательство.
6. Report копирует Markdown: для одного замера — его числа и выводы, для двух замеров одного теста — таблицу сравнения A и B. Время в отчёте — в UTC.
7. Для двух замеров Delivery (с версии 0.5) под таблицей появятся обе гистограммы интервалов: A — контуром, B — заливкой.
8. «Импорт…» добавляет JSON, который кто-то сохранил кнопкой «Сохранить», — например, замер такой же мыши из Discussions, — и его можно сравнить со своими, как обычный. Импортированные замеры помечены.

## Что значат колонки сравнения
• A (раньше) / B (позже) — значения из более раннего и более позднего замера.
• Δ — разница B − A.
• B vs A — «лучше», «хуже» или «так же» с учётом того, что для этого показателя лучше: например, Delivery score — больше, IQR и Missed slots — меньше, Acceleration — ближе к нулю. Разница меньше 0,5% считается «так же».

## Где хранится
Каждый замер — отдельный JSON-файл в %AppData%\InputProbe\history на этом ПК. Никуда не отправляется. Кнопка «Открыть папку» показывает их, «Удалить» и «Очистить всё» стирают безвозвратно. Время хранится в UTC, а показывается по вашим часам.
Портативный режим: положите рядом с InputProbe.exe файл с именем portable (можно portable.txt) — настройки и история будут в папке InputProbe-data рядом с программой, и на ПК не останется следов.
""",
"""
## How to use it
1. Run a test as usual — it is saved here by itself (if "Keep runs in History" is on).
2. Change one thing: the USB port, polling rate, receiver position, pad, a Windows setting.
3. Run the same test again.
4. Select both runs (Ctrl+click) and press Compare.
5. Repeat a couple of times to be sure: one run is a hint, not proof.
6. Report copies Markdown: for one run its numbers and findings, for two runs of one test an A vs B comparison table. Times in the report are UTC.
7. For two Delivery runs (made with 0.5 or later) both interval histograms appear under the table: A as an outline, B filled.
8. "Import…" adds a JSON someone saved with the Save button — say, a run of the same mouse from Discussions — to compare with your own like any other. Imported runs are marked.

## What the comparison columns mean
• A (earlier) / B (later) — values from the earlier and the later run.
• Δ — the difference B − A.
• B vs A — "better", "worse" or "same", knowing which direction is good for that number: e.g. Delivery score higher, IQR and missed slots lower, acceleration closer to zero. Differences under 0.5% count as the same.

## Where it is stored
Each run is a JSON file in %AppData%\InputProbe\history on this PC. Nothing is sent anywhere. "Open folder" shows them; "Delete" and "Clear all" remove them for good. Times are stored in UTC and shown on your clock.
Portable mode: put a file named portable (portable.txt is fine) next to InputProbe.exe and settings and history go to the InputProbe-data folder next to the program, leaving nothing on the PC.
"""),

        ["help.system.sum"] = (
            "System — настройки Windows, которые влияют на мышь или на замеры. Только просмотр: InputProbe ничего не меняет.",
            "System — Windows settings that affect the mouse or the measurements. View only: InputProbe changes nothing."),
        ["help.system.body"] = (
"""
## Как читать
• Зелёный — настройка в хорошем для игр и замеров состоянии.
• Оранжевый — стоит обратить внимание: например, включено ускорение указателя или ноутбук работает от батареи.
• Серый — для справки: на ровность мыши напрямую не влияет или нет надёжных данных о влиянии.

## Как пользоваться
1. Пройдитесь по оранжевым пунктам — под каждым написано, где это меняется в Windows.
2. Меняйте по одной настройке и после каждой делайте одинаковый замер — сравнить их можно на вкладке History.
3. Не меняйте то, что работает: многие «твики» из интернета не дают измеримой разницы. InputProbe честно пишет, где опубликованных данных нет.
""",
"""
## How to read it
• Green — the setting is in a good state for games and measurements.
• Orange — worth a look: e.g. pointer acceleration is on or the laptop runs on battery.
• Grey — for reference: no direct effect on mouse steadiness, or no solid data about an effect.

## How to use it
1. Go through the orange items — each says where to change it in Windows.
2. Change one setting at a time and run the same test after each — compare them on the History tab.
3. Do not change what works: many "tweaks" from the internet make no measurable difference. InputProbe says honestly where there is no published data.
"""),
    };
}
