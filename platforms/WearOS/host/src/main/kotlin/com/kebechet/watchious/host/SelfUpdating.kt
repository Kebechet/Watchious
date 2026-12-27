package com.kebechet.watchious.host

import android.content.Context
import android.icu.text.MeasureFormat
import android.icu.util.Measure
import android.icu.util.MeasureUnit
import android.text.format.DateFormat
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.LongState
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.runtime.withFrameMillis
import androidx.compose.ui.platform.LocalContext
import java.time.Instant
import java.time.ZoneId
import java.time.ZonedDateTime
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle
import java.time.temporal.ChronoUnit
import java.util.Date
import java.util.Locale
import kotlinx.coroutines.delay

// The texts and rings that the watch updates by itself (Label.cs, ProgressView.cs), as SwiftUI does on an Apple Watch: C# sends their
// dates once.

// In milliseconds since 1970. Only a test has another one.
internal val LocalClock = staticCompositionLocalOf<() -> Long> { System::currentTimeMillis }

// How often the system has updated the dimmed screen, about once a minute. In between the watch may sleep, and a delay with it.
internal val LocalAmbientUpdates = compositionLocalOf { 0 }

private const val SECOND = 1_000L
private const val MINUTE = 60 * SECOND

// Instead of seconds that would stand still, as SwiftUI does.
private const val HIDDEN_SECONDS = "--"

// About two pixels of a ring around the whole screen. Fewer steps look jerky, and more of them can't be seen.
private const val RING_STEPS = 720
private const val SHORTEST_STEP = 16L

internal data class TimerInterval(val start: Long, val end: Long, val countsDown: Boolean) {
    fun seconds(now: Long): Long {
        val time = now.coerceIn(start, end)
        return if (countsDown) secondsUntil(end, time) else (time - start) / SECOND
    }

    fun fraction(now: Long): Float {
        val elapsed = if (end == start) 1f else (now.coerceIn(start, end) - start).toFloat() / (end - start)
        return if (countsDown) 1 - elapsed else elapsed
    }
}

internal fun UiNode.timerInterval(): TimerInterval? {
    val start = attribute("TimerStart")?.toLongOrNull() ?: return null
    val end = attribute("TimerEnd")?.toLongOrNull() ?: return null
    return TimerInterval(start, end, attribute("CountsDown") != "false")
}

// Whether the text has digits that change while someone looks at it.
internal fun UiNode.isCounting(): Boolean = attribute("TimerStart") != null || (attribute("Date") != null && attribute("DateStyle") !in listOf("Time", "Date"))

// What a Label shows.
@Composable
internal fun UiNode.shownText(): String {
    val ambientText = attribute("AmbientText")
    if (ambientText != null && LocalIsAmbient.current) {
        return ambientText
    }
    val timer = timerInterval()
    val date = attribute("Date")?.toLongOrNull()
    return when {
        timer != null -> timerText(timer)
        date != null -> dateText(date)
        else -> joinedText()
    }
}

// The time that a ring or a bar with this timer shows.
@Composable
internal fun rememberNow(timer: TimerInterval?): LongState {
    val isAmbient = LocalIsAmbient.current
    return rememberNow(timer, isAmbient) { now ->
        if (timer == null || now >= timer.end) {
            null
        } else {
            val step = if (isAmbient) MINUTE else ((timer.end - timer.start) / RING_STEPS).coerceIn(SHORTEST_STEP, SECOND)
            step - Math.floorMod(now - timer.start, step)
        }
    }
}

@Composable
private fun timerText(timer: TimerInterval): String {
    val isAmbient = LocalIsAmbient.current
    val now by rememberNow(timer, isAmbient) { now ->
        if (now < timer.end) untilNextChange(now, if (timer.countsDown) timer.end else timer.start, isAmbient) else null
    }
    val isRunning = now >= timer.start && now < timer.end
    return clockText(timer.seconds(now), hidesSeconds = isAmbient && isRunning, LocalContext.current.locale)
}

@Composable
private fun UiNode.dateText(date: Long): String {
    val context = LocalContext.current
    val isAmbient = LocalIsAmbient.current
    val style = attribute("DateStyle")
    val now by rememberNow(date, style, isAmbient) { now ->
        val showsSeconds = style == "Timer" || Math.abs(now - date) < (if (style == "Offset") 1 else 60) * MINUTE
        when (style) {
            "Relative", "Offset", "Timer" -> untilNextChange(now, date, hidesSeconds = isAmbient || !showsSeconds)
            else -> null
        }
    }
    return when (style) {
        "Time" -> DateFormat.getTimeFormat(context).format(Date(date))
        "Date" -> DateTimeFormatter.ofLocalizedDate(FormatStyle.LONG).withLocale(context.locale).format(date.atZone())
        "Relative" -> distance(date, now, hidesSeconds = isAmbient).format(context.locale, MeasureFormat.FormatWidth.SHORT)
        "Offset" -> (if (now < date) "\u2212" else "+") +
            distance(date, now, hidesSeconds = isAmbient).take(1).format(context.locale, MeasureFormat.FormatWidth.WIDE)
        "Timer" -> clockText(if (now < date) secondsUntil(date, now) else (now - date) / SECOND, hidesSeconds = isAmbient, context.locale)
        else -> {
            reportUnknownValue(style, "DateStyle", type)
            ""
        }
    }
}

// The time now. Read again after what untilNextChange says, or never where that is null.
@Composable
private fun rememberNow(vararg keys: Any?, untilNextChange: (Long) -> Long?): LongState {
    val clock = LocalClock.current
    val now = remember { mutableLongStateOf(0) }
    remember(*keys, clock) { now.longValue = clock() }
    LaunchedEffect(*keys, clock, LocalAmbientUpdates.current) {
        now.longValue = clock()
        while (true) {
            delay(untilNextChange(now.longValue) ?: break)
            // Comes only once the app is on the screen, so nothing runs behind another one.
            withFrameMillis { now.longValue = clock() }
        }
    }
    return now
}

// Until the text of a moment that is so far away is another one.
private fun untilNextChange(now: Long, moment: Long, hidesSeconds: Boolean): Long {
    val step = if (hidesSeconds) MINUTE else SECOND
    // 4:00 is followed by 3:59: on the way to a moment, the minute changes a second after it was whole.
    val change = if (hidesSeconds && now < moment) moment + SECOND else moment
    return step - Math.floorMod(now - change, step)
}

// Whole seconds that are still to come, so that 0:00 is the moment itself.
private fun secondsUntil(moment: Long, now: Long): Long = -Math.floorDiv(now - moment, SECOND)

private fun clockText(seconds: Long, hidesSeconds: Boolean, locale: Locale): String {
    val hours = seconds / 3600
    val minutes = seconds / 60 % 60
    val lastPart = if (hidesSeconds) HIDDEN_SECONDS else String.format(locale, "%02d", seconds % 60)
    return if (hours > 0) String.format(locale, "%d:%02d:%s", hours, minutes, lastPart) else String.format(locale, "%d:%s", minutes, lastPart)
}

private val UNITS = listOf(
    ChronoUnit.YEARS to MeasureUnit.YEAR,
    ChronoUnit.MONTHS to MeasureUnit.MONTH,
    ChronoUnit.DAYS to MeasureUnit.DAY,
    ChronoUnit.HOURS to MeasureUnit.HOUR,
    ChronoUnit.MINUTES to MeasureUnit.MINUTE,
    ChronoUnit.SECONDS to MeasureUnit.SECOND,
)

// In the largest unit that fits and the next one, as SwiftUI: "1 hr 0 min", but "1 day" without its 0 hours.
private fun distance(date: Long, now: Long, hidesSeconds: Boolean): List<Measure> {
    val (from, to) = if (now < date) {
        val rounded = date - secondsUntil(date, now) * SECOND
        rounded.atZone() to date.atZone()
    } else {
        date.atZone() to now.atZone()
    }
    val units = if (hidesSeconds) UNITS.dropLast(1) else UNITS
    val largest = units.indexOfFirst { (unit, _) -> unit.between(from, to) > 0 }.let { if (it < 0) units.lastIndex else it }
    val (unit, measureUnit) = units[largest]
    val amount = unit.between(from, to)
    val next = units.getOrNull(largest + 1)?.let { (nextUnit, nextMeasureUnit) ->
        Measure(nextUnit.between(from.plus(amount, unit), to), nextMeasureUnit)
            .takeIf { it.number != 0L || unit in listOf(ChronoUnit.HOURS, ChronoUnit.MINUTES) }
    }
    return listOfNotNull(Measure(amount, measureUnit), next)
}

internal fun List<Measure>.format(locale: Locale, width: MeasureFormat.FormatWidth): String =
    MeasureFormat.getInstance(locale, width).formatMeasures(*toTypedArray())

private fun Long.atZone(): ZonedDateTime = Instant.ofEpochMilli(this).atZone(ZoneId.systemDefault())

internal val Context.locale: Locale
    get() = resources.configuration.locales[0]
