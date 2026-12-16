using System.Globalization;
using InputProbe.Core.Analysis;

namespace InputProbe.Core.Localization;

public enum Lang { Ru, En, Zh }

/// <summary>
/// All user-visible text, in Russian and English. Analysis results carry keys; the UI formats them.
/// Names of tests and measurements (Delivery score, True DPI, Chatter, Rollover…) are English in both languages,
/// so they match what reviews, forums and other tools call them; explanations follow the interface language.
/// </summary>
public static partial class L
{
    public static Lang Current { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    {
        "ru" => Lang.Ru,
        "zh" => Lang.Zh,
        _ => Lang.En,
    };

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Current switch
    {
        Lang.Ru => "ru-RU",
        Lang.Zh => "zh-CN",
        _ => "en-US",
    });

    public static event Action? Changed;

    public static void Set(Lang lang)
    {
        if (Current == lang) return;
        Current = lang;
        Changed?.Invoke();
    }

    public static string T(string key)
    {
        if (Current == Lang.Zh && (Zh.TryGetValue(key, out var zh) || ZhHelp.TryGetValue(key, out zh))) return zh;
        if (Table.TryGetValue(key, out var v) || Help.TryGetValue(key, out v) || More.TryGetValue(key, out v))
            return Current == Lang.Ru ? v.Ru : v.En; // Chinese falls back to English if a text is missing
        return "[" + key + "]";
    }

    /// <summary>The Simplified Chinese texts (for tests: every key must have one, with the same placeholders).</summary>
    public static IReadOnlyDictionary<string, string> Chinese => Zh.Concat(ZhHelp).ToDictionary(kv => kv.Key, kv => kv.Value);

    public static string F(string key, params object[] args)
    {
        try { return string.Format(Culture, T(key), args); }
        catch (FormatException) { return T(key); }
    }

    public static string Format(Note n) =>
        (n.Points > 0 ? $"−{n.Points.ToString("0.0", Culture)}  " : "") + F(n.Key, n.Args);

    public static IEnumerable<KeyValuePair<string, (string Ru, string En)>> All => Table.Concat(Help).Concat(More);

    private static readonly Dictionary<string, (string Ru, string En)> Table = new()
    {
        // ---------- app ----------
        ["app.title"] = ("InputProbe — тестер устройств ввода", "InputProbe — input device tester"),
        ["app.lang"] = ("Язык:", "Language:"),
        ["app.promise"] = ("Только чтение: InputProbe ничего не меняет в Windows, не требует прав администратора и не выходит в интернет.",
                           "Read-only: InputProbe changes nothing in Windows, needs no administrator rights and never goes online."),
        ["app.capture.error"] = ("Не удалось запустить захват Raw Input: {0}", "Raw Input capture could not start: {0}"),

        ["tab.delivery"] = ("Mouse Delivery", "Mouse Delivery"),
        ["tab.sensor"] = ("Mouse Sensor", "Mouse Sensor"),
        ["tab.clicks"] = ("Clicks", "Clicks"),
        ["tab.keyboard"] = ("Keyboard", "Keyboard"),
        ["tab.gamepad"] = ("Controller", "Controller"),
        ["tab.devices"] = ("Devices", "Devices"),

        ["help.show"] = ("▸ Подробная инструкция и что значат показатели", "▸ Step-by-step guide and what the numbers mean"),
        ["help.hide"] = ("▾ Скрыть инструкцию", "▾ Hide the guide"),

        // ---------- common ui ----------
        ["ui.device"] = ("Устройство:", "Device:"),
        ["ui.device.auto"] = ("Авто — та, что двигается", "Auto — the one that moves"),
        ["ui.duration"] = ("Длительность:", "Duration:"),
        ["ui.seconds"] = ("{0} с", "{0} s"),
        ["ui.manual"] = ("до «Стоп»", "until Stop"),
        ["ui.start"] = ("Старт", "Start"),
        ["ui.stop"] = ("Стоп", "Stop"),
        ["ui.save"] = ("Сохранить…", "Save…"),
        ["ui.refresh"] = ("Обновить", "Refresh"),
        ["ui.ready"] = ("Готово к тесту.", "Ready."),
        ["ui.waiting.move"] = ("Начните двигать — запись начнётся, когда движение станет непрерывным.", "Start moving — recording begins once the movement is continuous."),
        ["ui.recording"] = ("Запись… осталось {0:0.0} с, отчётов: {1}", "Recording… {0:0.0} s left, reports: {1}"),
        ["ui.recording.manual"] = ("Запись… {0:0.0} с, отчётов: {1}. Нажмите «Стоп» или пробел, когда закончите.", "Recording… {0:0.0} s, reports: {1}. Press Stop or Space when done."),
        ["ui.done"] = ("Готово. Результат ниже.", "Done. The result is below."),
        ["ui.live.rate"] = ("Live: {0} отч/с", "Live: {0} reports/s"),
        ["ui.saved"] = ("Сохранено: {0}", "Saved: {0}"),
        ["ui.nothing"] = ("Нет данных за этот прогон.", "No data in this run."),
        ["ui.threshold"] = ("Chatter threshold, мс:", "Chatter threshold, ms:"),
        ["ui.tab.left"] = ("Переключение вкладки остановило запись.", "Switching tabs stopped the recording."),

        // ---------- delivery page ----------
        ["dl.target"] = ("Polling rate в ПО мыши:", "Polling rate in mouse software:"),
        ["dl.target.auto"] = ("Определить", "Detect"),
        ["dl.score"] = ("Delivery score: {0:0.0} / 10", "Delivery score: {0:0.0} / 10"),
        ["dl.score.invalid"] = ("Delivery score: —", "Delivery score: —"),
        ["dl.rate"] = ("Report rate: {0} Гц{1} · Average rate: {2:0.0} отч/с · Delivered slots: {3:0.00}%", "Report rate: {0} Hz{1} · Average rate: {2:0.0} reports/s · Delivered slots: {3:0.00}%"),
        ["dl.rate.user"] = (" (задано вами)", " (set by you)"),
        ["dl.rate.detected"] = (" (определено)", " (detected)"),
        ["dl.metrics"] = ("Median interval: {0:0.0} мкс · IQR: {1:0.0} · p1: {2:0.0} · p99: {3:0.0} · p99.9: {4:0.0} · Max: {5:0.0} мкс\r\nGaps: {6} (Missed slots: {7}) · Slow-movement pauses: {8} · Batched: {9:0.0}% · Longest gap: {10:0.00} мс на {11:0.00} с",
                          "Median interval: {0:0.0} µs · IQR: {1:0.0} · p1: {2:0.0} · p99: {3:0.0} · p99.9: {4:0.0} · Max: {5:0.0} µs\r\nGaps: {6} (Missed slots: {7}) · Slow-movement pauses: {8} · Batched: {9:0.0}% · Longest gap: {10:0.00} ms at {11:0.00} s"),
        ["dl.chart"] = ("Интервалы между отчётами (мкс) по времени. Зелёный — On time, красный — Gap (пропуск), оранжевый — Delayed (отчёт опоздал, но не потерян), серый — Slow-movement pause, синий — Batched. Пунктир — номинальный период.",
                        "Intervals between reports (µs) over time. Green — on time, red — gap, orange — delayed (late but not lost), grey — slow-movement pause, blue — batched. The dashed line is the nominal period."),

        ["delivery.invalid.none"] = ("Отчётов почти нет — устройство не двигалось?", "Almost no reports — did the device move?"),
        ["delivery.invalid.few"] = ("Слишком мало данных (нужно ≥ 2 с и ≥ 200 интервалов). Двигайте устройство всё время записи.", "Too little data (needs ≥ 2 s and ≥ 200 intervals). Keep moving the device for the whole run."),
        ["delivery.limited.slow"] = ("Ограниченный результат: больше половины отчётов несли ≤ 1 отсчёта — двигайте быстрее или поднимите DPI.", "Limited result: over half of the reports carried ≤ 1 count — move faster or raise the DPI."),
        ["delivery.cost.missed"] = ("Missed slots: {0}% ({1}) — пропущены при быстром движении.", "Missed slots: {0}% ({1}) while moving fast."),
        ["delivery.cost.tail"] = ("Delay tail: p99 = {0} мкс, это {1}× периода.", "Delay tail: p99 = {0} µs, {1}× the period."),
        ["delivery.cost.jitter"] = ("Jitter: IQR {0} мкс ({1}% периода) — неровный ритм.", "Jitter: IQR {0} µs ({1}% of the period) — uneven rhythm."),
        ["delivery.cost.batched"] = ("Batched: {0}% отчётов пришли пачками — Windows отдала их разом.", "Batched: {0}% of reports arrived in batches — Windows handed them over at once."),
        ["delivery.cost.stalls"] = ("Stalls: {0}, самое длинное {1} мс.", "Stalls: {0}, the longest {1} ms."),
        ["delivery.info.nonstandard"] = ("Report rate {0} Гц нестандартный (Bluetooth или особый режим) — сравнивайте только с такими же прогонами.", "Report rate {0} Hz is not standard (Bluetooth or a special mode) — compare only with similar runs."),
        ["delivery.warn.userhz"] = ("Вы указали {0} Гц, а по данным похоже на {1} Гц. Проверьте polling rate в ПО мыши.", "You set {0} Hz, but the data looks like {1} Hz. Check the polling rate in the mouse software."),
        ["delivery.info.delayed"] = ("Delayed: {0} — отчёт пришёл позже, но следующий пришёл раньше и догнал сетку. Ничего не потеряно: это задержка на стороне ПК, в Missed slots не входит.", "Delayed: {0} — a report arrived late, but the next one came sooner and caught up. Nothing was lost: this is a delay on the PC side and is not counted as missed slots."),
        ["delivery.info.usbhub"] = ("Мышь подключена через USB-хаб ({0} шт. между ней и контроллером) — это может быть хаб монитора или передняя панель корпуса. Попробуйте порт прямо на материнской плате и сравните.", "The mouse is connected through a USB hub ({0} between it and the controller) — a monitor's hub or the case's front panel counts too. Try a port directly on the motherboard and compare."),
        ["delivery.info.slowgaps"] = ("Slow-movement pauses: {0} — мыши нечего было отправлять, в оценку не входят.", "Slow-movement pauses: {0} — the mouse had nothing to send; not scored."),
        ["delivery.good.clean"] = ("Отчёты пришли ровно, без пропусков и пачек.", "Reports arrived evenly, without gaps or batches."),
        ["delivery.good.minor"] = ("Отчёты пришли ровно. Мелочи слишком малы, чтобы влиять на оценку: Gaps {0} (Missed slots: {1}), Batched: {2}, самый длинный интервал {3} мс.",
                                   "Reports arrived evenly. Minor events too small to affect the score: gaps {0} (missed slots: {1}), batched reports: {2}, longest interval {3} ms."),

        // ---------- sensor page ----------
        ["sn.mode"] = ("Тест:", "Test:"),
        ["sn.mode.dpi"] = ("True DPI", "True DPI"),
        ["sn.mode.accel"] = ("Acceleration", "Acceleration"),
        ["sn.mode.track"] = ("Tracking & Speed", "Tracking & Speed"),
        ["sn.distance"] = ("Distance между упорами, см:", "Distance between stops, cm:"),
        ["sn.claimed"] = ("DPI в ПО мыши (0 — не знаю):", "DPI in mouse software (0 — unknown):"),
        ["sn.cpi"] = ("True DPI: {0:0} (Spread между проходами {1:0.0}%)", "True DPI: {0:0} (spread between passes {1:0.0}%)"),
        ["sn.accel"] = ("Acceleration: {0:+0.0;−0.0;0.0}% (быстрые проходы к медленным) · Speed {1:0.00} → {2:0.00} м/с", "Acceleration: {0:+0.0;−0.0;0.0}% (fast passes vs slow) · Speed {1:0.00} → {2:0.00} m/s"),
        ["sn.track"] = ("Peak speed: {0} · Straightness: {1:0.00}% · Tracking losses: {2}", "Peak speed: {0} · Straightness: {1:0.00}% · Tracking losses: {2}"),
        ["sn.strokes"] = ("Passes", "Passes"),
        ["sn.col.n"] = ("Pass", "Pass"),
        ["sn.col.counts"] = ("Counts", "Counts"),
        ["sn.col.value"] = ("DPI / Speed", "DPI / Speed"),
        ["sn.col.angle"] = ("Angle", "Angle"),
        ["sn.col.time"] = ("Time, s", "Time, s"),

        ["dpi.none"] = ("Не найдено ни одного годного прохода. Двигайте мышь от упора до упора с паузами.", "No usable pass found. Move the mouse from stop to stop, pausing in between."),
        ["dpi.few"] = ("Проходов всего {0} — для надёжности сделайте хотя бы 4.", "Only {0} passes — make at least 4 for a reliable result."),
        ["dpi.spread"] = ("Spread {0}% — проходы заметно разной длины: упоры не жёсткие или проход не по прямой.", "Spread {0}% — passes of noticeably different length: stops not fixed or a pass not straight."),
        ["dpi.match"] = ("Совпадает с DPI в ПО ({0:+0.0;−0.0;0}%).", "Matches the DPI set in software ({0:+0.0;−0.0;0}%)."),
        ["dpi.off"] = ("Отличается от DPI в ПО на {0:+0.0;−0.0;0}%.", "Differs from the DPI set in software by {0:+0.0;−0.0;0}%."),
        ["dpi.faroff"] = ("Сильно отличается от DPI в ПО: {0:+0.0;−0.0;0}%.", "Far from the DPI set in software: {0:+0.0;−0.0;0}%."),
        ["dpi.hand"] = ("Точность зависит от упоров и руки: ±1–2% — это норма.", "Accuracy depends on the stops and your hand: ±1–2% is normal."),
        ["sensor.excluded"] = ("Отброшено проходов: {0} из {1} — не прямые или сильно другой длины (например, путь курсора к кнопке). В таблице они серые со значком ✗.", "Passes left out: {0} of {1} — not straight or of a very different length (e.g. the pointer moving to a button). Shown grey with ✗ in the table."),
        ["accel.few"] = ("Годных проходов {0} — нужно хотя бы 6 (лучше 12+), медленных и быстрых.", "{0} usable passes — needs at least 6 (better 12+), slow and fast."),
        ["accel.narrow"] = ("Быстрые проходы ненамного быстрее медленных — сделайте разницу заметнее.", "Fast passes are not much faster than slow ones — make the difference larger."),
        ["accel.noisy"] = ("Проходы с одной скоростью отличаются друг от друга на {0}% — упоры не жёсткие, и рука вносит больше, чем возможное ускорение. Поставьте настоящие упоры (книги, край коврика).", "Passes at the same speed differ by {0}% — the stops are not fixed and the hand adds more than any acceleration. Use real stops (books, the pad's edge)."),
        ["accel.none"] = ("Acceleration не видно ({0:+0.0;−0.0;0}% — в пределах точности руки).", "No acceleration ({0:+0.0;−0.0;0}% — within hand accuracy)."),
        ["accel.maybe"] = ("Возможно слабое acceleration: {0:+0.0;−0.0;0}%. Повторите тест с жёсткими упорами.", "Possibly slight acceleration: {0:+0.0;−0.0;0}%. Repeat with hard stops."),
        ["accel.positive"] = ("Похоже на positive acceleration: быстрые проходы дают на {0:+0.0;−0.0;0}% больше отсчётов.", "Looks like positive acceleration: fast passes give {0:+0.0;−0.0;0}% more counts."),
        ["accel.negative"] = ("Похоже на negative acceleration или потерю трекинга: {0:+0.0;−0.0;0}% отсчётов на быстрых проходах.", "Looks like negative acceleration or tracking loss: {0:+0.0;−0.0;0}% counts on fast passes."),
        ["accel.os"] = ("Это ускорение самой мыши (сенсор/прошивка). «Повышенная точность указателя» Windows сюда не входит.", "This is the mouse's own acceleration (sensor/firmware). Windows' \"Enhance pointer precision\" is not included."),
        ["track.none"] = ("Проходов не найдено.", "No passes found."),
        ["track.noglitch"] = ("Tracking losses не найдено.", "No tracking losses found."),
        ["track.glitch"] = ("Tracking losses: {0} — сенсор выдал отскок назад на высокой скорости. Проверьте коврик и чистоту сенсора.", "Tracking losses: {0} — the sensor reported a backward jump at speed. Check the pad and the sensor window."),
        ["track.straight"] = ("Straightness {0}% — линии ровные.", "Straightness {0}% — lines are straight."),
        ["track.curvy"] = ("Straightness {0}% — это в основном рука; у сенсора с angle snapping было бы близко к 0.", "Straightness {0}% — mostly the hand; a sensor with angle snapping would be close to 0."),
        ["sensor.cpi.saved"] = ("Скорость посчитана по True DPI {0}, измеренному раньше для этой мыши. Если вы меняли DPI кнопкой или в ПО мыши, введите новое значение или повторите тест True DPI.", "Speeds use True DPI {0}, measured earlier for this mouse. If you changed the DPI with a button or in the mouse software, enter the new value or run True DPI again."),
        ["track.nocpi"] = ("Скорость в м/с появится, если задать DPI или сначала пройти тест True DPI.", "Speed in m/s appears once you set the DPI or run the True DPI test first."),

        // ---------- clicks ----------
        ["ck.area"] = ("Кликайте здесь (учитываются клики в любом месте)", "Click here (clicks anywhere count)"),
        ["ck.summary"] = ("Presses: {0} · Max CPS: {1}", "Presses: {0} · Max CPS: {1}"),
        ["ck.col.button"] = ("Button", "Button"),
        ["ck.col.presses"] = ("Presses", "Presses"),
        ["ck.col.hold"] = ("Hold, ms (median / min)", "Hold, ms (median / min)"),
        ["ck.col.gap"] = ("Min gap, ms", "Min gap, ms"),
        ["ck.col.chatter"] = ("Chatter", "Chatter"),
        ["ck.col.short"] = ("Short presses", "Short presses"),
        ["ck.btn.0"] = ("Left", "Left"),
        ["ck.btn.1"] = ("Right", "Right"),
        ["ck.btn.2"] = ("Middle", "Middle"),
        ["ck.btn.3"] = ("Back (M4)", "Back (M4)"),
        ["ck.btn.4"] = ("Forward (M5)", "Forward (M5)"),
        ["click.none"] = ("Нажатий не было.", "No presses."),
        ["click.clean"] = ("{0} нажатий, Chatter нет.", "{0} presses, no chatter."),
        ["click.chatter"] = ("Chatter: {0} раз(а) кнопка «отпустилась и нажалась» быстрее {1} мс. Если вы не делали двойной клик — переключатель изнашивается.", "Chatter: {0} time(s) a button released and pressed again within {1} ms. If you did not double-click, the switch is wearing out."),
        ["click.short"] = ("Short presses: {0} нажатий короче {1} мс — так коротко палец не нажимает, похоже на ложное срабатывание.", "Short presses: {0} presses shorter than {1} ms — too short for a finger, looks like a false trigger."),

        // ---------- keyboard ----------
        ["kb.typehere"] = ("Печатайте здесь…", "Type here…"),
        ["kb.held"] = ("Held now: {0}", "Held now: {0}"),
        ["kb.summary"] = ("Presses: {0} · Rollover: {1} · Max per second: {2}", "Presses: {0} · Rollover: {1} · Max per second: {2}"),
        ["kb.col.key"] = ("Key", "Key"),
        ["kb.col.repeat"] = ("Auto-repeat", "Auto-repeat"),
        ["key.none"] = ("Нажатий не было.", "No key presses."),
        ["key.clean"] = ("{0} нажатий, Chatter нет.", "{0} presses, no chatter."),
        ["key.rapidtrigger"] = ("Если клавиатура магнитная (Hall effect) с Rapid Trigger, такие быстрые повторы и короткие нажатия даёт чувствительная настройка RT, а не износ. Проверьте ещё раз с выключенным Rapid Trigger или с большей дистанцией срабатывания.", "If the keyboard is magnetic (Hall effect) with Rapid Trigger, such fast re-presses and short presses come from a sensitive RT setting, not wear. Test again with Rapid Trigger off or a larger actuation distance."),
        ["key.chatter"] = ("Chatter: {0} раз(а) быстрее {1} мс между отпусканием и нажатием.", "Chatter: {0} time(s) faster than {1} ms between release and press."),
        ["key.short"] = ("Short presses: {0} нажатий короче {1} мс — похоже на ложное срабатывание.", "Short presses: {0} presses shorter than {1} ms — looks like a false trigger."),
        ["key.rate"] = ("Polling rate (estimate): ~{0} Гц (по {1} интервалам).", "Polling rate (estimate): ~{0} Hz (from {1} intervals)."),
        ["key.rate.odd"] = ("Polling rate (estimate): ~{0} Гц, нестандартный (по {1} интервалам).", "Polling rate (estimate): ~{0} Hz, non-standard (from {1} intervals)."),
        ["key.rate.few"] = ("Для оценки Polling rate поколотите по нескольким клавишам сразу.", "Mash several keys at once to estimate the polling rate."),
        ["key.rollover"] = ("Rollover: {0} клавиш распознано одновременно.", "Rollover: {0} keys recognized at once."),
        ["key.rollover.low"] = ("Rollover: {0}. Если зажимали больше — клавиатура ограничивает число одновременных нажатий (или проверка не проводилась).", "Rollover: {0}. If you held more, the keyboard limits simultaneous keys (or this was not tested)."),

        // ---------- gamepad ----------
        ["gp.source"] = ("Источник:", "Source:"),
        ["gp.source.xinput"] = ("XInput, слот {0}{1}", "XInput, slot {0}{1}"),
        ["gp.connected"] = (" — подключён", " — connected"),
        ["gp.disconnected"] = (" — пусто", " — empty"),
        ["gp.source.hid"] = ("HID: {0}", "HID: {0}"),
        ["gp.test.delivery"] = ("Delivery", "Delivery"),
        ["gp.test.idle"] = ("Stick Drift", "Stick Drift"),
        ["gp.test.range"] = ("Range & Triggers", "Range & Triggers"),
        ["gp.needxinput"] = ("Этот тест читает положение стиков через XInput — выберите слот XInput.", "This test reads stick positions via XInput — pick an XInput slot."),
        ["capture.dropped"] = ("Во время замера программа потеряла {0} отчётов: окно не успевало их забирать. Результат недостоверен — повторите замер, закрыв тяжёлые программы.", "InputProbe lost {0} reports during this run because the window could not keep up. The result is not reliable: run it again with heavy programs closed."),
        ["capture.late"] = ("{0} раз очередь Raw Input не удалось прочитать сразу: часть отчётов пришла позже и с неточным временем. Тайминг этого замера ненадёжен.", "{0} times the Raw Input queue could not be read at once, so some reports arrived late with inexact times. The timing of this run is not reliable."),
        ["kb.focus.lost"] = ("Тест остановлен: окно InputProbe потеряло фокус. Клавиши, зажатые в этот момент, в результат не вошли.", "Test stopped: the InputProbe window lost focus. Keys held at that moment are left out of the result."),
        ["sys.copy"] = ("Copy diagnostics", "Copy diagnostics"),
        ["sys.copied"] = ("Скопировано: проверки и USB-подключения устройств в Markdown. Без путей устройств и серийных номеров — можно вставлять в обсуждение.", "Copied: the checks and the USB connections of the devices, as Markdown. No device paths or serial numbers — ready to paste into a discussion."),
        // ---------- wheel ----------
        ["ck.wheel"] = ("Колесо", "Wheel"),
        ["wheel.none"] = ("Колесо не крутили.", "The wheel was not turned."),
        ["wheel.clean"] = ("Колесо: {0} щелчков, ни одного шага в обратную сторону.", "Wheel: {0} notches, no step the wrong way."),
        ["wheel.reversal"] = ("Wheel reversals: {0} раз(а) колесо посреди прокрутки шагнуло в обратную сторону — страница дёргается назад. Так изнашивается энкодер колеса.", "Wheel reversals: {0} times the wheel stepped the wrong way in the middle of a scroll — the page jumps back. This is how a wheel encoder wears out."),
        ["wheel.onedir"] = ("Колесо крутили только в одну сторону — прокрутите и вверх, и вниз, чтобы проверить оба направления.", "The wheel was turned one way only — scroll both up and down to check both directions."),
        ["wheel.hires"] = ("Колесо высокого разрешения (шаги меньше одного щелчка) — так бывает у колёс со свободным вращением и у некоторых драйверов.", "High-resolution wheel (steps smaller than a notch) — free-spinning wheels and some drivers do this."),
        // ---------- controller buttons ----------
        ["gp.test.buttons"] = ("Buttons", "Buttons"),
        ["gp.btn.xinput"] = ("XInput видит кнопки только в отчётах геймпада (обычно раз в 4–8 мс), поэтому каждый такой Chatter — кнопка, отпущенная на один-два отчёта. Это бывает и от износа, и от перекатывания пальца по крестовине. Проверьте подозрительную кнопку отдельно: 30 обычных нажатий только ею.", "XInput sees buttons only in the pad's reports (usually every 4–8 ms), so each such chatter is a button released for one or two reports. Wear does that, and so does rolling a thumb over the D-pad. Check the suspect button on its own: 30 normal presses of it alone."),
        ["gp.btn.chatter"] = ("chatter {0}", "chatter {0}"),
        ["padbtn.none"] = ("Кнопки не нажимали.", "No buttons were pressed."),
        ["padbtn.clean"] = ("{0} нажатий, Chatter нет.", "{0} presses, no chatter."),
        ["padbtn.chatter"] = ("Chatter: {0} раз(а) кнопка «отпустилась и нажалась» быстрее {1} мс — так дребезжит изношенная кнопка (часто бамперы и стики L3/R3).", "Chatter: {0} times a button released and pressed again faster than {1} ms — a worn button bounces like this (often the bumpers and L3/R3)."),
        ["padbtn.short"] = ("Short presses: {0} нажатий короче {1} мс — палец так коротко не нажимает.", "Short presses: {0} presses shorter than {1} ms — a finger does not press that briefly."),
        // ---------- angle snapping ----------
        ["track.snapping"] = ("Похоже на Angle snapping: в {0} из {1} длинных проходов поперечная ось не сдвинулась ни на один отсчёт. Рука так ровно не водит — вероятно, сенсор или ПО мыши выпрямляет линии. Проверьте настройку «Angle snapping» / «Straight line» в ПО мыши.", "Looks like angle snapping: in {0} of {1} long swipes the cross axis did not move a single count. A hand is never that straight — the sensor or the mouse software probably straightens lines. Check an \"Angle snapping\" / \"Straight line\" setting in the mouse software."),
        // ---------- wake-up ----------
        ["wake.about"] = ("Wake-up — как мышь (особенно беспроводная) возобновляет отчёты после покоя: не приходят ли первые отчёты пачкой или реже, и через сколько частота становится ровной.", "Wake-up — how a mouse (a wireless one especially) resumes its reports after resting: whether the first ones come in a bunch or slowly, and how soon the rate is steady."),
        ["wake.idle"] = ("Покой:", "Rest:"),
        ["wake.start"] = ("Wake-up", "Wake-up"),
        ["wake.quiet"] = ("Не трогайте мышь… ещё {0:0.0} с", "Do not touch the mouse… {0:0.0} s more"),
        ["wake.go"] = ("Теперь резко сдвиньте мышь и водите её ещё около секунды.", "Now move the mouse sharply and keep moving it for about a second."),
        ["wake.few"] = ("Слишком мало отчётов после пробуждения — после резкого движения продолжайте водить мышью около секунды.", "Too few reports after waking — after the sharp move, keep moving the mouse for about a second."),
        ["wake.unsettled"] = ("Частота так и не стала ровной за время записи — повторите, водя мышью непрерывно.", "The rate never became steady during the recording — try again, moving the mouse without stopping."),
        ["wake.settle.fast"] = ("Settle time: {0} мс — мышь почти сразу вышла на ровную частоту.", "Settle time: {0} ms — the mouse was at a steady rate almost at once."),
        ["wake.settle.slow"] = ("Settle time: {0} мс — после покоя мышь не сразу выходит на ровную частоту. У беспроводных мышей так проявляется режим энергосбережения.", "Settle time: {0} ms — after resting the mouse takes a while to reach a steady rate. Wireless mice show their power saving like this."),
        ["wake.batched"] = ("В первые 100 мс {0} отчётов пришли пачкой — накопились, пока мышь просыпалась.", "In the first 100 ms {0} reports arrived in a batch — queued while the mouse was waking up."),
        ["wake.limit"] = ("ПК видит только момент прихода первого отчёта, а не момент движения руки, поэтому саму задержку пробуждения здесь измерить нельзя — только то, как отчёты идут после неё.", "The PC only sees when the first report arrives, not when the hand moved, so the wake-up delay itself cannot be measured here — only how the reports flow after it."),
        ["km.tip"] = ("{0}: нажатий {1} · Hold {2} / {3} · Min gap {4} · Chatter {5} · Short {6}", "{0}: {1} presses · hold {2} / {3} · min gap {4} · chatter {5} · short {6}"),
        ["km.ms"] = ("{0:0.0} мс", "{0:0.0} ms"),
        ["km.tip.none"] = ("{0}: в этом тесте не нажималась", "{0}: not pressed in this test"),
        ["hist.hist"] = ("Гистограммы интервалов обоих замеров: высота — доля интервалов этой длины (логарифмическая шкала), поэтому замеры разной длины сравниваются честно. Чем уже и выше столбик на 1,0T, тем ровнее.", "Interval histograms of both runs: height is the share of intervals of that length (log scale), so runs of different length compare fairly. The narrower and taller the bar at 1.0T, the steadier."),
        ["hist.hist.legend"] = ("A — контур, B — заливка", "A — outline, B — filled"),
        ["track.jitter"] = ("Поперечное дрожание: в прямых проходах поперечная ось меняла направление в {0}% соседних отчётов (из {1}). Рука уводит в одну сторону, а сенсор с шумом дёргается туда-сюда почти каждый отчёт. Так бывает на высоком DPI, на неподходящем коврике или с грязным сенсором — попробуйте DPI ниже или другой коврик.", "Cross-axis jitter: in straight swipes the cross axis changed direction in {0}% of consecutive reports (of {1}). A hand drifts to one side; a noisy sensor flips back and forth almost every report. High DPI, an unsuitable pad or a dirty sensor do this — try a lower DPI or another pad."),
        ["hist.portable"] = ("Портативный режим: настройки и история — в папке InputProbe-data рядом с программой.", "Portable mode: settings and history are in the InputProbe-data folder next to the program."),
        ["hist.import"] = ("Импорт…", "Import…"),
        ["hist.imported"] = ("импорт", "imported"),
        ["hist.import.done"] = ("Импортировано замеров: {0}. Их можно сравнивать со своими, как обычные.", "Runs imported: {0}. Compare them with your own like any other."),
        ["hist.import.big"] = ("Файл слишком большой для результата InputProbe.", "The file is too large for an InputProbe result."),
        ["host.stalls"] = ("Во время замера сам ПК {0} раз(а) замирал больше чем на 2 мс (самое долгое — {1} мс): фоновые программы, драйверы или энергосбережение.", "During the run the PC itself paused for more than 2 ms {0} time(s) (the longest {1} ms): background programs, drivers or power saving."),
        ["host.blame"] = ("{0} из {1} пропусков и опозданий пришлись на моменты, когда замирал сам ПК: скорее всего, их причина — ПК, а не мышь. Закройте фоновые программы и повторите.", "{0} of {1} gaps and delays fell into moments when the PC itself paused: they are most likely caused by the PC, not the mouse. Close background programs and run again."),
        ["host.some"] = ("{0} из {1} пропусков и опозданий совпали с паузами ПК, остальные — нет: часть вызвана ПК, часть — мышью, приёмником или USB.", "{0} of {1} gaps and delays coincided with PC pauses and the rest did not: some come from the PC, some from the mouse, its receiver or USB."),
        ["host.clean"] = ("Во время всех {0} пропусков и опозданий ПК работал без пауз: их причина — мышь, приёмник или USB, а не нагрузка ПК.", "During all {0} gaps and delays the PC ran without pausing: they come from the mouse, its receiver or USB, not from PC load."),
        ["dl.repeat"] = ("Повторы:", "Repeats:"),
        ["dl.repeat.1"] = ("1 замер", "1 run"),
        ["dl.repeat.3"] = ("3 подряд (дольше в 3 раза)", "3 in a row (3× as long)"),
        ["delivery.repeat.steady"] = ("Повтор ×{2}: оценки {0}, разброс {1} — результат устойчивый. Показана средняя часть.", "Repeated ×{2}: scores {0}, spread {1} — the result holds. The middle part is shown."),
        ["delivery.repeat.varies"] = ("Повтор ×{2}: оценки {0}, разброс {1} — результат меняется от прогона к прогону: ищите то, что мешает непостоянно (фоновые программы, Wi-Fi, положение приёмника). Показана средняя часть.", "Repeated ×{2}: scores {0}, spread {1} — the result changes from run to run: look for something that interferes now and then (background programs, Wi-Fi, receiver position). The middle part is shown."),
        ["a11y.open"] = ("Открыть", "Open"),
        ["a11y.chart.intervals"] = ("График интервалов между отчётами", "Chart of intervals between reports"),
        ["a11y.chart.intervals.desc"] = ("Медиана {0:0.0} мкс, пропусков {1}, опозданий {2}, самый длинный интервал {3:0.00} мс.", "Median {0:0.0} µs, {1} gaps, {2} delayed, longest interval {3:0.00} ms."),
        ["a11y.chart.hist"] = ("Гистограмма длин интервалов", "Histogram of interval lengths"),
        ["a11y.keymap"] = ("Схема клавиатуры", "Keyboard map"),
        ["a11y.keymap.desc"] = ("Нажималось клавиш: {0}, с дребезгом: {1}, зажато сейчас: {2}.", "Keys pressed: {0}, with chatter: {1}, held now: {2}."),
        ["gp.xinput.note"] = ("XInput: отчёт засчитывается, когда меняется состояние, и время ограничено опросом драйвера. Для точного тайминга физического геймпада используйте источник HID.", "XInput: a report counts when the state changes, and timing is limited by the driver poll. For exact timing of a physical pad use the HID source."),
        ["gp.idle"] = ("Left: Offset {0:0.0}%, Noise {1:0.00}% · Right: Offset {2:0.0}%, Noise {3:0.00}%", "Left: Offset {0:0.0}%, Noise {1:0.00}% · Right: Offset {2:0.0}%, Noise {3:0.00}%"),
        ["gp.range"] = ("Left: Outer range {0:0}%, Out-of-round {1:0.0}% · Right: Outer range {2:0}%, Out-of-round {3:0.0}% · Triggers: {4}/{5} из 255", "Left: Outer range {0:0}%, Out-of-round {1:0.0}% · Right: Outer range {2:0}%, Out-of-round {3:0.0}% · Triggers: {4}/{5} of 255"),
        ["gp.none"] = ("Геймпады не найдены. Подключите геймпад — список обновится сам.", "No controllers found. Connect one — the list updates by itself."),
        ["pad.idle.few"] = ("Слишком мало данных о состоянии геймпада.", "Too few controller states."),
        ["pad.idle.center"] = ("Stick {0}: в центре (Offset {1}%).", "Stick {0}: centred (offset {1}%)."),
        ["pad.idle.offset"] = ("Stick {0}: Offset {1}% — обычная мёртвая зона в игре это скроет.", "Stick {0}: offset {1}% — a usual in-game deadzone hides it."),
        ["pad.idle.drift"] = ("Stick {0}: Drift {1}% — больше обычной мёртвой зоны, в играх может «ехать».", "Stick {0}: drift {1}% — beyond a usual deadzone; may move in games."),
        ["pad.idle.noise"] = ("Stick {0}: Noise {1}% в покое.", "Stick {0}: noise {1}% at rest."),
        ["pad.idle.trigger"] = ("Trigger в покое показывает {0} из 255.", "A trigger at rest reads {0} of 255."),
        ["pad.idle.ghost"] = ("Ghost presses: {0} — кнопки «нажались» сами.", "Ghost presses: {0} — buttons pressed by themselves."),
        ["pad.range.coverage"] = ("Stick {0}: обведено только {1}% направлений — обведите край полностью.", "Stick {0}: only {1}% of directions covered — circle the whole edge."),
        ["pad.range.full"] = ("Stick {0}: полный ход (Outer range {1}%).", "Stick {0}: full travel (outer range {1}%)."),
        ["pad.range.short"] = ("Stick {0}: не доходит до края — Outer range {1}%.", "Stick {0}: does not reach the edge — outer range {1}%."),
        ["pad.range.round"] = ("Stick {0}: круглый ход (Out-of-round {1}%).", "Stick {0}: round travel (out-of-round {1}%)."),
        ["pad.range.uneven"] = ("Stick {0}: неровный ход (Out-of-round {1}%).", "Stick {0}: uneven travel (out-of-round {1}%)."),
        ["pad.range.square"] = ("Stick {0}: квадратный выход (Out-of-round {1}% относительно круга) — драйвер растягивает ход стика до квадрата, в диагоналях он доходит до углов. Для XInput и Steam Input это норма, не износ.", "Stick {0}: square output (out-of-round {1}% against a circle) — the driver stretches the stick to a square, so the diagonals reach the corners. Normal for XInput and Steam Input, not wear."),
        ["pad.idle.deadzone"] = ("Stick {0}: ровно 0 без малейшего шума — драйвер или Steam Input обрезает центр мёртвой зоной. Дрейф меньше этой зоны здесь не виден; для проверки самого стика используйте источник HID или отключите мёртвую зону.", "Stick {0}: exactly 0 with no noise at all — a driver or Steam Input deadzone is cutting the centre. Drift smaller than that deadzone cannot be seen here; to check the stick itself, use the HID source or turn the deadzone off."),
        ["pad.trig.start"] = ("{0}: значение сразу прыгает с 0 на {1} ({2}% хода) — в начале хода мёртвая зона (драйвер, ПО или сам курок): первая часть нажатия ничего не делает.", "{0}: the value jumps from 0 straight to {1} ({2}% of travel) — a deadzone at the start (driver, software or the trigger itself): the first part of the pull does nothing."),
        ["pad.trig.end"] = ("{0}: значение прыгает с {1} сразу на 255 (последние {2}% хода) — мёртвая зона в конце: полное значение наступает раньше упора.", "{0}: the value jumps from {1} straight to 255 (the last {2}% of travel) — a deadzone at the end: full value comes before the trigger bottoms out."),
        ["pad.trig.fast"] = ("{0}: курок выжали слишком быстро, чтобы оценить мёртвые зоны — выжимайте его медленно, 2–3 секунды до упора.", "{0}: the trigger was pulled too fast to judge deadzones — pull it slowly, 2–3 seconds to the end."),
        ["pad.trig.full"] = ("Triggers доходят до конца ({0}/{1}).", "Triggers reach the end ({0}/{1})."),
        ["pad.trig.short"] = ("Triggers не дошли до 255: {0}/{1}. Выжмите до упора или проверьте мёртвую зону в ПО.", "Triggers did not reach 255: {0}/{1}. Pull fully or check the deadzone in the pad's software."),
        ["pad.provisional"] = ("Пороги для стиков и курков предварительные.", "Stick and trigger thresholds are provisional."),

        // ---------- devices ----------
        ["dv.col.type"] = ("Type", "Type"),
        ["dv.col.name"] = ("Name", "Name"),
        ["dv.col.ids"] = ("VID:PID", "VID:PID"),
        ["dv.col.conn"] = ("Connection", "Connection"),
        ["dv.col.rate"] = ("Reports/s", "Reports/s"),
        ["dv.type.Mouse"] = ("Mouse", "Mouse"),
        ["dv.type.Keyboard"] = ("Keyboard", "Keyboard"),
        ["dv.type.Hid"] = ("Controller", "Controller"),
        ["dv.conn.Unknown"] = ("unknown", "unknown"),
        ["dv.conn.Usb"] = ("USB", "USB"),
        ["dv.conn.Bluetooth"] = ("Bluetooth", "Bluetooth"),
        ["dv.conn.Virtual"] = ("virtual", "virtual"),
        ["dv.system"] = ("Windows {0} · таймер {1:0.0} МГц · логических процессоров: {2} · .NET {3}", "Windows {0} · timer {1:0.0} MHz · logical processors: {2} · .NET {3}"),
    };
}
