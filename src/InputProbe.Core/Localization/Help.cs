namespace InputProbe.Core.Localization;

/// <summary>
/// In-app guides: how to measure correctly, and what every number means.
/// Markup understood by the UI: "## Heading", "1. step", "• Term — meaning", "! warning", plain paragraph.
/// </summary>
public static partial class L
{
    private static readonly Dictionary<string, (string Ru, string En)> Help = new()
    {
        // =====================================================================================================
        ["help.delivery.sum"] = (
            "Mouse Delivery — насколько ровно отчёты мыши приходят в Windows. Нажмите «Старт» и 10 с непрерывно водите мышью широкими быстрыми кругами.",
            "Mouse Delivery — how evenly your mouse's reports reach Windows. Press Start and move the mouse in wide, fast circles for 10 s."),
        ["help.delivery.body"] = (
"""
## Как измерять
1. Закройте игры, браузер, лаунчеры и оверлеи (Discord, Steam, OBS, GeForce/Radeon). Античит тоже лучше выгрузить. Чем меньше работает в фоне, тем честнее результат.
2. Подключите кабель или приёмник прямо в задние USB-порты материнской платы — не в хаб, не в передние порты корпуса и не в монитор. Приёмник держите ближе к мыши (удлинитель из комплекта), подальше от Wi-Fi-роутера и USB 3 накопителей.
3. В ПО мыши выберите polling rate и DPI. Для 4000–8000 Гц ставьте DPI 1600–3200: при низком DPI и медленном движении мыши просто нечего отправлять, и половина слотов пустует.
4. Здесь выберите Device («Авто» — запишется та мышь, которой вы начнёте двигать), Duration 10 с и «Polling rate в ПО мыши» — то же значение, что в ПО (или «Определить»).
5. Нажмите «Старт». Запись начнётся сама, когда движение станет непрерывным (0,2 с), поэтому случайный сдвиг при клике не испортит замер.
6. Всё время записи водите мышью широкими быстрыми кругами, не останавливаясь и не отрывая от коврика. Остановки дают «Slow-movement pauses» — их программа не считает ошибкой, но и данных меньше.
7. Сделайте 2–3 прогона. Меняйте только одну вещь за раз (порт, polling rate, место приёмника) и сравнивайте — так видно, что реально влияет.

## Что значат показатели
• Delivery score — оценка ровности от 1 до 10. Не зависит от частоты: ровные 1000 Гц и ровные 8000 Гц обе получают 10. 9–10 — отлично, 7–9 — заметные сбои, ниже 7 — стоит искать причину. Под оценкой написано, за что сняты баллы.
• Report rate — частота отчётов (polling rate): заданная вами или определённая по данным. Стандартные значения: 125, 250, 500, 1000, 2000, 4000, 8000 Гц.
• Average rate — сколько отчётов реально пришло в секунду. Немного ниже Report rate — нормально, если вы где-то замедлялись.
• Delivered slots — какой процент «слотов» (1 слот = 1 период, например 1 мс при 1000 Гц) получил отчёт во время быстрого движения. 99,9% и выше — отлично.
• Median interval — типичное время между отчётами. Должно совпадать с периодом: 1000 мкс при 1000 Гц, 250 мкс при 4000 Гц, 125 мкс при 8000 Гц.
• IQR (Jitter) — разброс средней половины интервалов. Чем меньше, тем ровнее ритм. Меньше 10% периода — хорошо (например, < 100 мкс при 1000 Гц).
• p1 / p99 / p99.9 — 1%, 99% и 99,9% интервалов короче этого значения. p99 и p99.9 показывают редкие задержки: если p99 больше 1,5 периода — ритм «дёргается».
• Max — самый длинный интервал за прогон.
• Gaps / Missed slots — пропуск: интервал длиннее 1,5 периода при быстром движении, после которого отчётов пришло меньше, чем прошло слотов. Missed slots — сколько отчётов не пришло в этих пропусках.
• Delayed — длинный интервал, за которым следующие отчёты пришли быстрее и догнали сетку: отчёт опоздал, но не потерян. Это задержка на стороне ПК, в оценку как пропуск не входит.
• Slow-movement pauses — паузы, когда мышь двигалась так медленно, что ей нечего было отправить. Это не ошибка и в оценку не входит.
• Batched — отчёты, которые Windows отдала программе одной пачкой. Это признак задержки в системе (загрузка CPU, драйверы), а не в мыши.
• Longest gap — самый длинный интервал (пропуск или Delayed) и на какой секунде прогона он был (его видно на графике).
• Stalls — интервалы длиннее 8 периодов (не меньше 4 мс): курсор в этот момент замирает, даже если отчёты потом пришли пачкой. Входят в оценку.
• PC pauses — пока идёт замер, программа следит, не замирает ли сам ПК (поток, который должен просыпаться каждую миллисекунду). Если пропуски совпали с такими паузами, виноват ПК — фоновые программы, драйверы, энергосбережение, а не мышь; если ПК работал ровно, причина в мыши, приёмнике или USB.
• Повторы — «3 подряд» записывают втрое дольше и делят запись на три части. Видны оценки всех трёх и разброс; показывается средняя часть. Разброс больше 0,5 — что-то мешает непостоянно.

## График
Каждая точка — один интервал. Зелёные — вовремя, красные — пропуски, оранжевые — Delayed, серые — паузы от медленного движения, синие — пачки. Пунктир — номинальный период. Ровная зелёная полоса у пунктира — идеальный результат.
Колесо мыши приближает участок, перетаскивание сдвигает, двойной клик возвращает весь прогон. Красная пунктирная линия — Longest gap. Наведите курсор на точку — появятся её время, длина и тип.

## Wake-up
1. Внизу вкладки выберите, сколько мышь должна лежать (беспроводные засыпают через 5–60 с), и нажмите Wake-up.
2. Не трогайте мышь, пока идёт отсчёт. Если сдвинете — отсчёт начнётся заново.
3. Когда появится «Теперь резко сдвиньте мышь», резко сдвиньте её и водите ещё около секунды.
• Settle time — через сколько миллисекунд после первого отчёта интервалы стали ровными. До 25 мс — мышь просыпается почти сразу.
• First interval — интервал между первым и вторым отчётом после покоя.
• First 100 ms — сколько отчётов пришло за первые 100 мс от ожидаемого при ровной частоте.
• Batched in first 100 ms — сколько из них пришло пачкой, накопившись, пока мышь просыпалась.

## Histogram
Под графиком — сколько интервалов какой длины, в периодах (T). У ровной мыши почти всё в одном узком столбике на 1,0T. Столбики около 2T, 3T — пропуски; слева от 0,5T — отчёты, пришедшие почти вместе. Высота в логарифмической шкале, чтобы были видны и редкие случаи.

! InputProbe меряет, когда отчёт пришёл в Windows. Это не задержка «клик → экран» и не то, что происходит внутри мыши.
""",
"""
## How to measure
1. Close games, the browser, launchers and overlays (Discord, Steam, OBS, GeForce/Radeon). Unload anti-cheat too. The less runs in the background, the fairer the result.
2. Plug the cable or receiver straight into the motherboard's rear USB ports — not a hub, the case's front ports or the monitor. Keep the receiver close to the mouse (use the extension), away from the Wi-Fi router and USB 3 drives.
3. In the mouse software pick the polling rate and DPI. For 4000–8000 Hz use 1600–3200 DPI: at low DPI and slow movement the mouse simply has nothing to send and half the slots stay empty.
4. Here pick the Device ("Auto" records the mouse you start moving), Duration 10 s and "Polling rate in mouse software" — the same value as in the software (or "Detect").
5. Press Start. Recording begins by itself once the movement is continuous (0.2 s), so a nudge while clicking does not spoil the run.
6. Keep moving the mouse in wide, fast circles for the whole run, without stopping or lifting it. Stops produce "slow-movement pauses" — not counted as errors, but less data.
7. Make 2–3 runs. Change one thing at a time (port, polling rate, receiver position) and compare — that shows what really matters.

## What the numbers mean
• Delivery score — steadiness from 1 to 10. Independent of the rate: a steady 1000 Hz and a steady 8000 Hz both get 10. 9–10 excellent, 7–9 noticeable hiccups, below 7 worth looking for a cause. The reasons for lost points are listed under the score.
• Report rate — the polling rate, as you set it or as detected. Standard values: 125, 250, 500, 1000, 2000, 4000, 8000 Hz.
• Average rate — reports actually received per second. Slightly below the report rate is normal if you slowed down somewhere.
• Delivered slots — the share of slots (1 slot = 1 period, e.g. 1 ms at 1000 Hz) that got a report while moving fast. 99.9% and above is excellent.
• Median interval — the typical time between reports. Should equal the period: 1000 µs at 1000 Hz, 250 µs at 4000 Hz, 125 µs at 8000 Hz.
• IQR (jitter) — the spread of the middle half of intervals. Smaller means a steadier rhythm. Under 10% of the period is good (e.g. < 100 µs at 1000 Hz).
• p1 / p99 / p99.9 — 1%, 99% and 99.9% of intervals are shorter than this. p99 and p99.9 show rare delays: p99 above 1.5 periods means the rhythm stutters.
• Max — the longest interval of the run.
• Gaps / Missed slots — a gap is an interval longer than 1.5 periods while moving fast, after which fewer reports arrived than slots went by. Missed slots is how many reports did not arrive in those gaps.
• Delayed — a long interval after which the next reports came sooner and caught up: the report was late, not lost. This is a delay on the PC side and is not scored as a gap.
• Slow-movement pauses — pauses when the mouse moved so slowly it had nothing to send. Not an error and not scored.
• Batched — reports Windows handed over together. A sign of delay in the system (CPU load, drivers), not in the mouse.
• Longest gap — the longest interval (a gap or a delayed report) and the second of the run it happened at (visible on the chart).
• Stalls — intervals longer than 8 periods (at least 4 ms): the cursor freezes for that moment even if the reports then arrive in a batch. Scored.
• PC pauses — during the run the program watches whether the PC itself freezes (a thread that should wake every millisecond). If gaps fall into such pauses, the PC is to blame — background programs, drivers, power saving — not the mouse; if the PC ran steadily, the cause is the mouse, its receiver or USB.
• Repeats — "3 in a row" records three times as long and cuts the recording into three parts. You see all three scores and the spread; the middle part is shown. A spread above 0.5 means something interferes now and then.

## Chart
Each dot is one interval. Green — on time, red — gaps, orange — delayed, grey — slow-movement pauses, blue — batches. The dashed line is the nominal period. A flat green band on the dashed line is a perfect result.
The mouse wheel zooms in, dragging pans, double-click shows the whole run again. The red dotted line marks the longest gap. Hover over a dot to see its time, length and kind.

## Wake-up
1. At the bottom of the tab pick how long the mouse must rest (wireless mice fall asleep after 5–60 s) and press Wake-up.
2. Do not touch the mouse while the countdown runs. If you move it, the countdown starts again.
3. When "Now move the mouse sharply" appears, move it sharply and keep moving for about a second.
• Settle time — how many milliseconds after the first report the intervals became steady. Up to 25 ms means the mouse wakes almost at once.
• First interval — the interval between the first and second report after the rest.
• First 100 ms — how many reports arrived in the first 100 ms, of those a steady rate would give.
• Batched in first 100 ms — how many of them arrived in a batch, queued while the mouse was waking.

## Histogram
Below the chart: how many intervals of each length, in periods (T). A steady mouse has almost everything in one narrow bar at 1.0T. Bars around 2T, 3T are gaps; left of 0.5T are reports that arrived almost together. Heights are logarithmic so rare cases stay visible.

! InputProbe measures when a report reached Windows. It is not click-to-screen latency and not what happens inside the mouse.
"""),

        // =====================================================================================================
        ["help.dpi.sum"] = (
            "True DPI — сколько отсчётов мышь реально выдаёт на дюйм. Нужны два жёстких упора на известном расстоянии; старт и стоп — пробелом.",
            "True DPI — how many counts per inch the mouse really reports. You need two hard stops at a known distance; start and stop with Space."),
        ["help.dpi.body"] = (
"""
## Что понадобится
Линейка и два жёстких упора: например, две толстые книги на коврике. Мышь должна упираться в них корпусом — тогда каждый проход получается одной длины. Без упоров рука ошибается на 5–10%.

## Как измерять
1. Положите мышь вплотную к левому упору. Поставьте правый упор так, чтобы между мышью и ним было ровно столько, сколько указано в поле Distance (по умолчанию 10 см). Удобно мерить по переднему краю мыши.
2. В поле «DPI в ПО мыши» впишите значение из ПО — программа сравнит с ним результат. Если не знаете — оставьте 0.
3. Нажмите пробел (или «Старт»). Пробел удобнее: мышь не нужно вести к кнопке.
4. Плавно ведите мышь по прямой до правого упора, задержитесь на ~0,5 с, ведите обратно до левого, снова пауза. Сделайте 6–10 проходов. Мышь не отрывайте.
5. Нажмите пробел, чтобы закончить.
6. Указатель Windows («Скорость указателя», «Повышенная точность») на результат не влияет — программа читает сырые отсчёты сенсора.

## Что значат показатели
• True DPI (CPI) — медиана отсчётов на дюйм по всем годным проходам. Это реальное разрешение сенсора.
• Deviation — насколько True DPI отличается от DPI в ПО. До ±3% — совпадает, 3–8% — заметное отличие, больше — сильное.
• Spread — разница между самым длинным и самым коротким проходом, в % от медианы. Больше 6% — упоры не жёсткие или проходы не по прямой; результат менее точный.
• Pass — одно движение от упора до упора. В таблице: Counts — отсчёты за проход, DPI / Speed — DPI по этому проходу, Angle — направление (0° — вправо, 180° — влево), Time — длительность.
• ✗ (серая строка) — проход отброшен: не прямой или сильно другой длины (например, путь курсора к кнопке «Стоп»).
""",
"""
## What you need
A ruler and two hard stops: e.g. two thick books on the pad. The mouse body should bump into them — then every pass has the same length. Without stops the hand is off by 5–10%.

## How to measure
1. Put the mouse against the left stop. Place the right stop so the gap between the mouse and it equals the Distance field (10 cm by default). Measuring at the mouse's front edge is easiest.
2. Enter the DPI from the mouse software — the result is compared with it. Leave 0 if unknown.
3. Press Space (or Start). Space is easier: the mouse does not need to travel to the button.
4. Move the mouse smoothly in a straight line to the right stop, pause ~0.5 s, move back to the left stop, pause again. Make 6–10 passes without lifting the mouse.
5. Press Space to finish.
6. Windows pointer settings ("Pointer speed", "Enhance pointer precision") do not affect the result — raw sensor counts are read.

## What the numbers mean
• True DPI (CPI) — the median counts per inch over all usable passes. The real sensor resolution.
• Deviation — how far True DPI is from the DPI in the software. Within ±3% matches, 3–8% noticeable, more is far off.
• Spread — the difference between the longest and shortest pass, in % of the median. Above 6% the stops are not fixed or passes are not straight; the result is less accurate.
• Pass — one move from stop to stop. In the table: Counts — counts in the pass, DPI / Speed — DPI from this pass, Angle — direction (0° right, 180° left), Time — duration.
• ✗ (grey row) — pass left out: not straight or of a very different length (e.g. the pointer moving to the Stop button).
"""),

        // =====================================================================================================
        ["help.accel.sum"] = (
            "Acceleration — меняет ли сенсор число отсчётов в зависимости от скорости. Медленные и быстрые проходы между теми же жёсткими упорами; старт и стоп — пробелом.",
            "Acceleration — whether the sensor changes its counts with speed. Slow and fast passes between the same hard stops; start and stop with Space."),
        ["help.accel.body"] = (
"""
## Как измерять
1. Нужны те же жёсткие упоры, что для True DPI, лучше на 20–30 см друг от друга: чем длиннее проход, тем точнее.
2. Лучше сначала пройти True DPI или вписать DPI — тогда скорость будет в м/с.
3. Нажмите пробел. Сделайте 6–8 очень медленных проходов от упора до упора (по 3–5 секунд каждый), с паузой ~0,5 с у каждого упора.
4. Затем 6–8 максимально резких быстрых проходов — как в игре, тоже с паузой у каждого упора.
5. Нажмите пробел. Важно: каждый проход — от упора до упора, без недоводов и перелётов.

## Что значат показатели
• Acceleration — на сколько процентов больше (или меньше) отсчётов дают быстрые проходы по сравнению с медленными. У хорошего сенсора — в пределах ±2%.
• Positive acceleration — при быстром движении курсор уходит дальше, чем при медленном. Negative — меньше (или сенсор теряет трекинг на скорости).
• Speed — средняя скорость медленных и быстрых проходов, м/с. Для честной проверки быстрые должны быть хотя бы в 2,5 раза быстрее медленных.
• Noise — если проходы на одной скорости уже сильно различаются, упоры не жёсткие, и программа не будет делать вывод об ускорении.
• Это ускорение самой мыши. «Повышенная точность указателя» Windows сюда не входит — её отключают отдельно в настройках мыши Windows.
""",
"""
## How to measure
1. Use the same hard stops as for True DPI, ideally 20–30 cm apart: the longer the pass, the more accurate.
2. Run True DPI first or enter the DPI — then speed is shown in m/s.
3. Press Space. Make 6–8 very slow passes from stop to stop (3–5 seconds each), pausing ~0.5 s at each stop.
4. Then 6–8 passes as sharp and fast as you can — like in a game, also pausing at each stop.
5. Press Space. Every pass must go from stop to stop, without falling short or overshooting.

## What the numbers mean
• Acceleration — how many percent more (or fewer) counts the fast passes give compared with the slow ones. A good sensor stays within ±2%.
• Positive acceleration — at speed the pointer travels further than when slow. Negative — less (or the sensor loses tracking at speed).
• Speed — the average speed of slow and fast passes, m/s. For a fair test fast passes should be at least 2.5× faster than slow ones.
• Noise — if passes at the same speed already differ a lot, the stops are not fixed and no conclusion about acceleration is drawn.
• This is the mouse's own acceleration. Windows' "Enhance pointer precision" is not included — it is turned off separately in Windows mouse settings.
"""),

        // =====================================================================================================
        ["help.track.sum"] = (
            "Tracking & Speed — прямолинейность, пиковая скорость и срывы трекинга сенсора на вашем коврике.",
            "Tracking & Speed — straightness, peak speed and sensor tracking losses on your pad."),
        ["help.track.body"] = (
"""
## Как измерять
1. Используйте свой обычный игровой коврик — срывы зависят от поверхности.
2. Впишите DPI или сначала пройдите True DPI — тогда скорость будет в м/с.
3. Нажмите пробел. Сделайте 5–6 ровных горизонтальных проводок с паузой между ними.
4. Затем 5–6 максимально резких рывков (flick), как в шутере, тоже с паузами.
5. Нажмите пробел.

## Что значат показатели
• Peak speed — наибольшая скорость за 4 мс окно, м/с (или отсчётов/с без DPI). Резкий рывок рукой — обычно 2–5 м/с.
• Straightness — среднее отклонение пути от прямой линии, в % длины прохода. У руки обычно 0,5–2%. У сенсора с angle snapping (искусственным «спрямлением») было бы почти 0.
• Tracking losses — срывы трекинга: один отчёт посреди быстрого движения вдруг указывает назад. Так бывает, когда сенсор теряет поверхность (грязный сенсор, неподходящий или прозрачный коврик, мышь оторвалась). Должно быть 0. Развороты руки срывами не считаются.
• Angle snapping — если в двух и более длинных проходах поперечная ось не сдвинулась ни на один отсчёт, программа предупредит: рука так ровно не водит, значит, сенсор или ПО мыши выпрямляет линии.
• Cross-axis flips — как часто в прямых проходах поперечная ось меняет направление от отчёта к отчёту. Рука уводит в одну сторону, поэтому обычно это доли процента; от 40% — шум сенсора (высокий DPI, коврик, грязь).
""",
"""
## How to measure
1. Use your usual gaming pad — tracking losses depend on the surface.
2. Enter the DPI or run True DPI first — then speed is shown in m/s.
3. Press Space. Make 5–6 straight horizontal swipes with pauses between them.
4. Then 5–6 flicks as fast as you can, like in a shooter, also with pauses.
5. Press Space.

## What the numbers mean
• Peak speed — the highest speed over a 4 ms window, m/s (or counts/s without DPI). A sharp flick by hand is usually 2–5 m/s.
• Straightness — the average deviation of the path from a straight line, in % of the pass length. A hand is typically 0.5–2%. A sensor with angle snapping (artificial straightening) would be close to 0.
• Tracking losses — a single report in the middle of a fast movement suddenly points backwards. This happens when the sensor loses the surface (dirty sensor, unsuitable or glass pad, mouse lifted). Should be 0. Turning around is not counted.
• Angle snapping — if in two or more long swipes the cross axis did not move a single count, you get a warning: a hand is never that straight, so the sensor or the mouse software is straightening lines.
• Cross-axis flips — how often, in straight swipes, the cross axis changes direction from one report to the next. A hand drifts to one side, so it is usually a fraction of a percent; 40% and more is sensor noise (high DPI, the pad, dirt).
"""),

        // =====================================================================================================
        ["help.clicks.sum"] = (
            "Clicks — проверка кнопок мыши на Chatter (ложный двойной клик от износа переключателя), длительность нажатий и скорость кликов.",
            "Clicks — checks the mouse buttons for chatter (false double clicks from a worn switch), press lengths and click speed."),
        ["help.clicks.body"] = (
"""
## Как измерять
1. Выберите Duration (20 с хватит) и оставьте Chatter threshold 30 мс.
2. Нажмите «Старт». Клики считаются в любом месте экрана, синее поле — просто для удобства.
3. Каждой кнопкой по очереди: 20–30 обычных одиночных кликов в спокойном темпе. Не делайте двойных кликов специально.
4. Затем 5–10 секунд кликайте как можно быстрее — так проверяется Max CPS и дребезг на скорости.
5. Если кнопка уже иногда «даблкликает» сама — кликайте ей подольше, дребезг проявляется не каждый раз.
6. Закончите пробелом или кнопкой «Стоп». Клик по «Стоп» в результат не попадает. Считается одна мышь — та, которой вы кликнули первой.
7. Колесо: прокрутите по одному щелчку 20–30 раз вниз, потом вверх, затем несколько раз быстро.

## Что значат показатели
• Presses — сколько нажатий засчитано.
• Hold (median / min) — сколько миллисекунд кнопка была зажата: типичное и самое короткое нажатие. Обычно 50–150 мс.
• Min gap — самая короткая пауза между отпусканием и следующим нажатием.
• Chatter — кнопка отпустилась и нажалась снова быстрее порога. Если вы кликали один раз, а засчитано два — это дребезг: переключатель изнашивается или у мыши маленький debounce. Должно быть 0.
• Short presses — нажатия короче 4 мс. Палец так коротко не нажимает — это ложное срабатывание.
• Max CPS — максимум кликов за одну секунду.
• Wheel reversals — сколько раз колесо посреди прокрутки шагнуло в обратную сторону (страница дёрнулась назад). Так изнашивается энкодер колеса. Должно быть 0.
• Chatter threshold — граница между «двойным кликом от дребезга» и «быстрым кликом человека». 30 мс подходит почти всем. Если вы очень быстро кликаете (jitter/butterfly) и получаете ложный Chatter — опустите порог до 15–20 мс.
""",
"""
## How to measure
1. Pick a Duration (20 s is enough) and leave the chatter threshold at 30 ms.
2. Press Start. Clicks anywhere on screen count; the blue area is just for convenience.
3. With each button in turn: 20–30 normal single clicks at a calm pace. Do not double-click on purpose.
4. Then click as fast as you can for 5–10 seconds — this checks Max CPS and chatter at speed.
5. If a button already double-clicks by itself sometimes, click it for longer: chatter does not show every time.
6. Finish with Space or the Stop button. The click on Stop is not counted. One mouse is measured: the one you clicked first.
7. Wheel: scroll one notch at a time 20–30 times down, then up, then a few times fast.

## What the numbers mean
• Presses — how many presses were counted.
• Hold (median / min) — how many milliseconds the button was held: typical and shortest press. Usually 50–150 ms.
• Min gap — the shortest pause between a release and the next press.
• Chatter — the button released and pressed again faster than the threshold. If you clicked once but two clicks were counted, that is chatter: the switch is wearing out or the mouse's debounce is too short. Should be 0.
• Short presses — presses shorter than 4 ms. A finger does not press that briefly — it is a false trigger.
• Max CPS — the most clicks within one second.
• Wheel reversals — how many times the wheel stepped the wrong way in the middle of a scroll (the page jumped back). This is how a wheel encoder wears out. Should be 0.
• Chatter threshold — the line between "a double click from bouncing" and "a fast human click". 30 ms suits almost everyone. If you click very fast (jitter/butterfly) and get false chatter, lower it to 15–20 ms.
"""),

        // =====================================================================================================
        ["help.keyboard.sum"] = (
            "Keyboard — Chatter клавиш, Rollover (сколько клавиш распознаётся одновременно) и оценка Polling rate. Записываются только нажатия в этом окне.",
            "Keyboard — key chatter, rollover (how many keys register at once) and a polling-rate estimate. Only keys pressed in this window are recorded."),
        ["help.keyboard.body"] = (
"""
## Как измерять
1. Выберите Duration (30 с) и нажмите «Старт». Курсор встанет в поле «Печатайте здесь» — окно InputProbe должно оставаться активным: нажатия в другие программы не записываются.
2. Chatter: 10–15 секунд печатайте обычный текст. Если какая-то клавиша иногда печатает символ дважды — понажимайте именно её.
3. Rollover: зажмите одновременно как можно больше клавиш — например, всеми пальцами ряд ASDF…JKL и подержите 1–2 секунды. Строка Held now покажет, сколько распознано.
4. Polling rate: несколько секунд колотите ладонью по группе клавиш сразу, много раз.
5. Нажмите «Стоп» мышью или дождитесь конца. Если переключиться на другое окно, тест остановится сам.
6. Схема клавиатуры показывает: синим — зажатые сейчас, зелёным — уже нажатые, жёлтым — с Short presses, красным — с Chatter. Так сразу видно клавишу, которая не срабатывает. Наведите курсор на клавишу — появятся её нажатия, удержание, минимальная пауза и дребезг.

## Что значат показатели
• Presses — сколько нажатий засчитано.
• Hold (median / min) — сколько клавиша была зажата: типичное и самое короткое нажатие.
• Min gap — самая короткая пауза между отпусканием и повторным нажатием той же клавиши.
• Chatter — клавиша отпустилась и нажалась снова быстрее порога: «двойной символ» от дребезга. Должно быть 0.
• Short presses — нажатия короче 4 мс — ложные срабатывания.
• Auto-repeat — повтор, который Windows делает, пока клавиша зажата. Это нормально и в Chatter не входит.
• Rollover (NKRO) — максимум клавиш, распознанных одновременно. 6 — классический 6KRO, больше — NKRO. Если зажали больше, а распознано меньше — клавиатура ограничивает одновременные нажатия.
• Polling rate (estimate) — оценка частоты опроса клавиатуры по минимальным интервалам между клавишами в разных отчётах. Это приблизительное значение, точнее его меряют для мыши.
""",
"""
## How to measure
1. Pick a Duration (30 s) and press Start. The caret goes to the "Type here" box — keep the InputProbe window active: keys pressed in other programs are not recorded.
2. Chatter: type normal text for 10–15 seconds. If some key sometimes types twice, press that one a lot.
3. Rollover: hold down as many keys as you can at once — e.g. the ASDF…JKL row with all fingers — for 1–2 seconds. The Held now line shows how many registered.
4. Polling rate: mash a group of keys with your palm many times for a few seconds.
5. Press Stop with the mouse or wait for the end. Switching to another window stops the test by itself.
6. The keyboard map shows keys held now in blue, already pressed in green, with short presses in yellow and with chatter in red, so a key that does not register stands out. Hover a key to see its presses, hold, shortest gap and chatter.

## What the numbers mean
• Presses — how many presses were counted.
• Hold (median / min) — how long the key was held: typical and shortest press.
• Min gap — the shortest pause between releasing and pressing the same key again.
• Chatter — the key released and pressed again faster than the threshold: a double character from bouncing. Should be 0.
• Short presses — presses shorter than 4 ms — false triggers.
• Auto-repeat — the repeat Windows makes while a key is held. Normal and not counted as chatter.
• Rollover (NKRO) — the most keys registered at once. 6 is classic 6KRO, more is NKRO. If you held more but fewer registered, the keyboard limits simultaneous keys.
• Polling rate (estimate) — an estimate of the keyboard's polling rate from the shortest intervals between keys in different reports. Approximate; the mouse tab measures rates exactly.
"""),

        // =====================================================================================================
        ["help.pad.sum"] = (
            "Controller — Delivery (ровность отчётов), Stick Drift (дрейф стиков), Range & Triggers (ход стиков и курков) и Buttons (дребезг кнопок). XInput видит и виртуальные геймпады Steam Input / DS4Windows.",
            "Controller — Delivery (report steadiness), Stick Drift, Range & Triggers and Buttons (button chatter). XInput also sees virtual pads from Steam Input / DS4Windows."),
        ["help.pad.body"] = (
"""
## Источник
• XInput — для Xbox-совместимых геймпадов и виртуальных (Steam Input, DS4Windows, ViGEm). Даёт положение стиков, курков и кнопок, поэтому работают все тесты.
• HID — физическое устройство напрямую, в обход драйверов-эмуляторов. Точный тайминг (Delivery), а у DualSense, DualShock 4, Switch Pro и обычных HID-геймпадов — ещё и стики с курками, прочитанные из их отчётов (best effort: какие оси куда, написано под видом стиков).

## Как измерять
1. Подключите геймпад кабелем (для сравнения потом можно беспроводно). Выберите источник — подключённый слот XInput помечен «подключён».
2. Delivery: нажмите кнопку теста и непрерывно вращайте оба стика полными кругами 10 с. Запись начнётся, когда движение станет непрерывным. «Повторы» и проверка пауз ПК работают так же, как на вкладке Mouse Delivery.
3. Stick Drift: положите геймпад на стол, нажмите кнопку теста и 10 с ничего не трогайте.
4. Range & Triggers: нажмите кнопку теста, затем медленно обведите каждый стик по самому краю 2–3 круга и плавно выжмите оба курка до упора. На виде стиков появится оранжевый контур фактического хода.
5. Buttons: нажмите кнопку теста и 20 с нажимайте все кнопки по очереди, по 10–20 раз каждую, особенно бамперы и L3/R3. Во время любого теста его кнопка становится «Стоп».

## Что значат показатели
• Delivery score, Report rate, IQR, p99 и остальное — то же, что на вкладке Mouse Delivery. Для XInput отчёт засчитывается, когда меняется состояние, поэтому вращать стики нужно всё время.
• Offset — среднее положение стика в покое, % от полного хода. До 3% — в центре, 3–8% — смещение, которое скрывает мёртвая зона игры, больше 8% — Drift (персонаж может «ехать» сам).
• Noise — дрожание значения в покое. Больше 1% — заметный шум.
• Ghost presses — кнопки, которые «нажались» сами, пока геймпад лежал.
• Chatter (Buttons) — кнопка отпустилась и нажалась снова быстрее 30 мс: дребезг изношенной кнопки. Должно быть 0.
• Outer range — насколько далеко стик доходит до края, % от максимума. 95% и выше — полный ход.
• Out-of-round — насколько контур хода отличается от круга. До 6% — круглый. Если контур квадратный (в диагоналях около 141%), программа так и скажет: это драйвер растягивает ход до квадрата, а не поломка.
• Trigger steps — сколько разных значений курок выдал по пути до упора. Чем больше, тем плавнее курок.
• Мёртвые зоны курков — если при медленном нажатии значение сразу прыгает с 0 на большое число или с числа заметно меньше 255 сразу на 255, программа покажет, какая часть хода теряется. Над шкалами LT/RT — текущее значение 0–255.
• Triggers — максимальное значение курков из 255. Если не доходит до 255 — курок не выжимается полностью или в ПО стоит мёртвая зона.
""",
"""
## Source
• XInput — for Xbox-compatible pads and virtual ones (Steam Input, DS4Windows, ViGEm). Gives stick, trigger and button positions, so all the tests work.
• HID — the physical device directly, bypassing emulator drivers. Exact timing (Delivery), and for DualSense, DualShock 4, Switch Pro and generic HID pads also sticks and triggers read from their reports (best effort: which axis goes where is shown under the stick view).

## How to measure
1. Connect the pad by cable (you can compare wireless afterwards). Pick the source — a connected XInput slot is marked "connected".
2. Delivery: press the test button and rotate both sticks in full circles continuously for 10 s. Recording starts once the movement is continuous. Repeats and the PC pause check work as on the Mouse Delivery tab.
3. Stick Drift: put the pad on the table, press the test button and touch nothing for 10 s.
4. Range & Triggers: press the test button, then slowly circle each stick along its very edge 2–3 times and pull both triggers all the way. An orange outline of the actual travel appears on the stick view.
5. Buttons: press the test button and for 20 s press every button in turn, 10–20 times each, the bumpers and L3/R3 especially. During any test its button becomes Stop.

## What the numbers mean
• Delivery score, report rate, IQR, p99 and the rest — the same as on the Mouse Delivery tab. For XInput a report counts when the state changes, so keep the sticks moving.
• Offset — the stick's average position at rest, % of full travel. Up to 3% centred, 3–8% an offset an in-game deadzone hides, above 8% drift (the character may move by itself).
• Noise — jitter of the value at rest. Above 1% is noticeable.
• Ghost presses — buttons that pressed by themselves while the pad lay still.
• Chatter (Buttons) — a button released and pressed again faster than 30 ms: a worn button bouncing. Should be 0.
• Outer range — how far the stick reaches toward the edge, % of maximum. 95% and above is full travel.
• Out-of-round — how much the travel outline differs from a circle. Up to 6% is round. If the outline is a square (diagonals near 141%), you are told so: the driver stretches the travel to a square; it is not a fault.
• Trigger steps — how many different values the trigger gave on its way to the end. More means a smoother trigger.
• Trigger deadzones — if on a slow pull the value jumps from 0 straight to a big number, or from well below 255 straight to 255, you are told how much of the travel is lost. Above the LT/RT bars is the live value, 0–255.
• Triggers — the highest trigger value out of 255. Below 255 means the trigger does not pull fully or the software sets a deadzone.
"""),

        // =====================================================================================================
        ["help.devices.sum"] = (
            "Devices — все мыши, клавиатуры и геймпады, которые видит Windows. Подвигайте устройством — Reports/s покажет его частоту отчётов.",
            "Devices — every mouse, keyboard and controller Windows sees. Move a device — Reports/s shows its report rate."),
        ["help.devices.body"] = (
"""
## Что здесь видно
• Type — Mouse, Keyboard или Controller. Одно физическое устройство часто видно несколько раз: например, игровая клавиатура или приёмник мыши регистрируют ещё и «мышь» и «клавиатуру» для дополнительных кнопок и макросов. Это нормально.
• Name — имя, которое сообщает само устройство. Если имени нет, показан тип.
• VID:PID — идентификаторы производителя и модели. По ним можно найти устройство в интернете.
• Connection — USB, Bluetooth или виртуальное устройство (эмулятор, удалённый рабочий стол).
• Reports/s — сколько отчётов устройство прислало за последнюю секунду. Если быстро водить мышью, здесь будет её polling rate. Частоту клавиатуры смотрите на вкладке Keyboard.

Наведите курсор на строку, чтобы увидеть системный путь устройства. Список обновляется сам при подключении и отключении.

## USB map
Ниже таблицы — дерево: USB-контроллер → хабы → устройство. Строки над деревом говорят коротко: устройство подключено к контроллеру напрямую или через хаб. Хабом Windows видит и переднюю панель корпуса, и USB-порты монитора. Для мышей с высокой частотой лучше порт напрямую на материнской плате. Bluetooth и виртуальные устройства на карте не показываются.
""",
"""
## What you see here
• Type — Mouse, Keyboard or Controller. One physical device often appears several times: a gaming keyboard or a mouse receiver also registers a "mouse" and a "keyboard" for extra buttons and macros. That is normal.
• Name — the name the device reports itself. If it has none, the type is shown.
• VID:PID — vendor and product IDs. Useful for looking the device up online.
• Connection — USB, Bluetooth or a virtual device (emulator, remote desktop).
• Reports/s — reports received from the device during the last second. Move the mouse fast and this shows its polling rate. For the keyboard's rate use the Keyboard tab.

Hover a row to see the device's system path. The list updates by itself when devices are plugged in or out.

## USB map
Below the table is a tree: USB controller → hubs → device. The lines above it say briefly whether a device is directly on the controller or behind a hub. Windows sees the case's front panel and a monitor's USB ports as hubs too. High-rate mice are best on a port directly on the motherboard. Bluetooth and virtual devices are not on the map.
"""),
    };
}
