package com.kebechet.watchious.host

import android.content.Context
import android.icu.text.MeasureFormat
import android.icu.util.Measure
import android.icu.util.MeasureUnit
import android.text.format.DateFormat
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.wear.compose.material3.DatePicker
import androidx.wear.compose.material3.Dialog
import androidx.wear.compose.material3.TimePicker
import androidx.wear.compose.material3.TimePickerDefaults
import androidx.wear.compose.material3.TimePickerType
import java.time.LocalDate
import java.time.LocalTime
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

internal val FULL_SCREEN_PICKERS = setOf("DatePicker", "TimePicker", "DurationPicker")

private val TIME_FORMAT = DateTimeFormatter.ofPattern("HH:mm:ss")

// A DatePicker, TimePicker or DurationPicker (DatePicker.cs, …): a row that opens Material's screen for it.
@Composable
internal fun FullScreenPicker(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    var isOpen by remember { mutableStateOf(false) }
    ChoiceRow(node, node.chosenText(LocalContext.current), modifier) { isOpen = true }
    Dialog(visible = isOpen, onDismissRequest = { isOpen = false }, modifier = Modifier.passesExtraButtonsOn()) {
        val attributeName = node.type.removeSuffix("Picker")
        // Not what C# sends while the user is choosing: Material's screen would begin anew.
        val chosen = remember { node.attribute(attributeName).orEmpty() }
        val choose = { value: String ->
            // A screen that fades out has its answer.
            if (isOpen) {
                isOpen = false
                if (value != node.attribute(attributeName)) {
                    node.dispatch("selected", value, dispatch)
                }
            }
        }
        when (node.type) {
            "DatePicker" -> {
                val earliest = remember { LocalDate.parse(node.attribute("MinimumDate")) }
                val latest = remember { LocalDate.parse(node.attribute("MaximumDate")).coerceAtLeast(earliest) }
                DatePicker(LocalDate.parse(chosen).coerceIn(earliest, latest), { choose(it.toString()) }, minValidDate = earliest, maxValidDate = latest)
            }
            "TimePicker" -> TimePicker(
                LocalTime.parse(chosen),
                { choose(it.format(TIME_FORMAT)) },
                timePickerType = if (node.attribute("ShowsSeconds") == "true") TimePickerType.HoursMinutesSeconds24H else TimePickerDefaults.timePickerType,
            )
            else -> TimePicker(
                LocalTime.ofSecondOfDay(chosen.toLong()),
                { choose(it.toSecondOfDay().toString()) },
                timePickerType = node.durationPickerType(),
            )
        }
    }
}

private fun UiNode.chosenText(context: Context): String = when (type) {
    "DatePicker" -> LocalDate.parse(attribute("Date")).format(DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(context.locale))
    "TimePicker" -> {
        val parts = (if (DateFormat.is24HourFormat(context)) "Hm" else "hm") + (if (attribute("ShowsSeconds") == "true") "s" else "")
        LocalTime.parse(attribute("Time")).format(DateTimeFormatter.ofPattern(DateFormat.getBestDateTimePattern(context.locale, parts), context.locale))
    }
    else -> durationParts().format(context.locale, MeasureFormat.FormatWidth.SHORT)
}

// Without the zeros: "1 hr 30 min".
private fun UiNode.durationParts(): List<Measure> {
    val time = LocalTime.ofSecondOfDay(attribute("Duration").orEmpty().toLong())
    val parts = listOf(
        Measure(time.hour, MeasureUnit.HOUR),
        Measure(time.minute, MeasureUnit.MINUTE),
        Measure(time.second, MeasureUnit.SECOND),
    )
    val shown = if (attribute("Units") == "HoursMinutes") parts.dropLast(1) else parts
    return shown.filter { it.number != 0 }.ifEmpty { shown.takeLast(1) }
}

// Material's DurationPicker comes with Wear Compose 1.8 (https://github.com/Kebechet/Watchious/issues/106). Until then a time of day has the same wheels.
private fun UiNode.durationPickerType(): TimePickerType = when (val units = attribute("Units")) {
    "HoursMinutesSeconds" -> TimePickerType.HoursMinutesSeconds24H
    "HoursMinutes" -> TimePickerType.HoursMinutes24H
    "MinutesSeconds" -> TimePickerType.MinutesSeconds
    else -> {
        reportUnknownValue(units, "Units", type)
        TimePickerType.HoursMinutesSeconds24H
    }
}
