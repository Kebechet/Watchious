package com.kebechet.watchious.host

import android.os.SystemClock
import android.view.HapticFeedbackConstants
import android.view.View
import android.view.ViewConfiguration
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableDoubleStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.disabled
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.setProgress
import androidx.compose.ui.semantics.stateDescription
import kotlinx.coroutines.delay
import java.text.NumberFormat
import kotlin.math.ceil
import kotlin.math.roundToInt
import kotlin.math.roundToLong
import kotlin.math.sign

// While the crown turns, C#'s answers to earlier steps arrive after newer steps and would set the value back: the
// control keeps its own value until the crown has rested this long, then follows C# again.
private const val REST_MILLIS = 500L

// The names that a control has for its range and its step in C#.
internal class RangeNames(val minimum: String, val maximum: String, val step: String)

// A control's Value, which the crown and buttons change step by step within its range.
internal class SteppedValue(val node: UiNode, private val names: RangeNames, private val view: View, val dispatch: EventDispatch) {
    val minimum: Double get() = node.attribute(names.minimum)?.toDoubleOrNull() ?: 0.0
    val maximum: Double get() = maxOf(node.attribute(names.maximum)?.toDoubleOrNull() ?: minimum, minimum)
    val sentValue: Double get() = node.attribute("Value")?.toDoubleOrNull() ?: minimum
    private val step: Double get() = node.attribute(names.step)?.toDoubleOrNull()?.takeIf { it > 0 } ?: 1.0

    var value by mutableDoubleStateOf(sentValue)
        private set
    var changedAt by mutableLongStateOf(0L)
        private set
    private var partialStep = 0f
    private var isChanging = false

    // How many steps the range has. Its last one is a smaller one if the steps don't end at the maximum.
    val stepCount: Int get() = ceil((maximum - minimum) / step - 1e-9).toInt()

    // How many steps the value is above the minimum.
    val position: Int get() = if (value >= maximum) stepCount else ((value - minimum) / step).roundToInt()

    val fraction: Float get() = if (maximum > minimum) ((value - minimum) / (maximum - minimum)).toFloat() else 0f

    suspend fun follow() {
        val rest = changedAt + REST_MILLIS - SystemClock.uptimeMillis()
        if (rest > 0) {
            delay(rest)
        }
        value = sentValue
        if (isChanging) {
            isChanging = false
            node.dispatch("idle", null, dispatch)
        }
    }

    // Returns whether that changed the value. Rounded to nine decimals: steps of 0.1 would otherwise add up to values like
    // 0.30000000000000004.
    fun change(steps: Int, hasHaptics: Boolean = true): Boolean {
        changedAt = SystemClock.uptimeMillis()
        val isContinuous = node.attribute("IsContinuous") == "true"
        val target = if (isContinuous) (position + steps).mod(stepCount + 1) else position + steps
        val next = ((minimum + target * step).coerceIn(minimum, maximum) * 1e9).roundToLong() / 1e9
        if (next == value) {
            return false
        }
        value = next
        isChanging = true
        if (hasHaptics && node.attribute("IsHapticFeedbackEnabled") != "false") {
            view.performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK)
        }
        node.dispatch("changed", next.toString(), dispatch)
        return true
    }

    fun changeTo(target: Double): Boolean {
        val steps = ((target - value) / step).roundToInt()
        return change(if (steps != 0) steps else (target - value).sign.toInt())
    }

    // One step per unit of the rotary axis (a detent of a rotating bezel), clockwise up, unless its Sensitivity is lower.
    fun turn(pixels: Float) {
        partialStep += pixels / ViewConfiguration.get(view.context).scaledVerticalScrollFactor / detentsPerStep()
        val steps = partialStep.toInt()
        if (steps != 0) {
            partialStep -= steps
            change(steps)
        }
    }

    private fun detentsPerStep(): Int = when (val sensitivity = node.attribute("Sensitivity")) {
        null, "High" -> 1
        "Medium" -> 2
        "Low" -> 4
        else -> {
            reportUnknownValue(sensitivity, "Sensitivity", node.type)
            1
        }
    }
}

@Composable
internal fun rememberSteppedValue(node: UiNode, names: RangeNames, dispatch: EventDispatch): SteppedValue {
    val view = LocalView.current
    val currentDispatch by rememberUpdatedState(dispatch)
    val stepped = remember(node, view) { SteppedValue(node, names, view) { id, name, value -> currentDispatch(id, name, value) } }
    LaunchedEffect(stepped, stepped.sentValue, stepped.changedAt) { stepped.follow() }
    return stepped
}

// The crown turns it, and TalkBack does like a slider.
@Composable
internal fun Modifier.stepped(value: SteppedValue, onTurn: () -> Unit = {}): Modifier {
    val isEnabled = LocalIsEnabled.current
    val spokenValue = numberText(value.value)
    val slider = semantics(mergeDescendants = true) {
        val range = value.minimum.toFloat()..value.maximum.toFloat()
        progressBarRangeInfo = ProgressBarRangeInfo(value.value.toFloat(), range, (value.stepCount - 1).coerceAtLeast(0))
        // Compose would say how many percent that is.
        stateDescription = spokenValue
        if (isEnabled) {
            setProgress { target -> value.changeTo(target.toDouble()) }
        } else {
            disabled()
        }
    }
    if (!isEnabled) {
        return slider
    }
    return slider.controlCrown(value.node, value.dispatch) { event ->
        value.turn(event.verticalScrollPixels)
        onTurn()
    }
}

// As it is written in the watch's language.
@Composable
internal fun numberText(value: Double): String {
    val locale = LocalConfiguration.current.locales[0]
    return remember(value, locale) { NumberFormat.getNumberInstance(locale).apply { maximumFractionDigits = 9 }.format(value) }
}
