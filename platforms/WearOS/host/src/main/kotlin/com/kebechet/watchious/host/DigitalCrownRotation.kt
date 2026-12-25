package com.kebechet.watchious.host

import android.os.SystemClock
import android.view.HapticFeedbackConstants
import android.view.ViewConfiguration
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableDoubleStateOf
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.disabled
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.setProgress
import androidx.compose.ui.semantics.stateDescription
import kotlinx.coroutines.delay
import java.math.BigDecimal
import kotlin.math.roundToInt
import kotlin.math.roundToLong
import kotlin.math.sign

// While the crown turns, C#'s answers to earlier steps arrive after newer steps and would set the value back: the
// control keeps its own value until the crown has rested this long, then follows C# again.
private const val CROWN_REST_MILLIS = 500L

// SwiftUI's digitalCrownRotation: the crown or the rotating bezel turns Value from From through Through, one step of By
// per unit of the rotary axis (a detent of a rotating bezel), clockwise up.
@Composable
internal fun WatchDigitalCrownRotation(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val from = node.attribute("From")?.toDoubleOrNull() ?: 0.0
    val through = maxOf(node.attribute("Through")?.toDoubleOrNull() ?: from, from)
    val by = node.attribute("By")?.toDoubleOrNull()?.takeIf { it > 0 } ?: 1.0
    val sentValue = node.attribute("Value")?.toDoubleOrNull() ?: from

    var value by remember { mutableDoubleStateOf(sentValue) }
    var lastTurnAt by remember { mutableLongStateOf(0L) }
    var partialStep by remember { mutableFloatStateOf(0f) }
    LaunchedEffect(sentValue, lastTurnAt) {
        val rest = lastTurnAt + CROWN_REST_MILLIS - SystemClock.uptimeMillis()
        if (rest > 0) {
            delay(rest)
        }
        value = sentValue
    }

    val view = LocalView.current
    val pixelsPerStep = remember(view) { ViewConfiguration.get(view.context).scaledVerticalScrollFactor }
    // Returns whether that changed the value.
    val turn = { steps: Int ->
        lastTurnAt = SystemClock.uptimeMillis()
        val next = step(value, steps, from, through, by)
        val isChanged = next != value
        if (isChanged) {
            value = next
            view.performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK)
            node.dispatch("changed", next.toString(), dispatch)
        }
        isChanged
    }
    val isEnabled = LocalIsEnabled.current
    val crown = if (isEnabled) {
        Modifier.controlCrown { event ->
            partialStep += event.verticalScrollPixels / pixelsPerStep
            val steps = partialStep.toInt()
            if (steps == 0) {
                return@controlCrown
            }
            partialStep -= steps
            turn(steps)
        }
    } else {
        Modifier
    }
    // TalkBack turns it like a slider.
    val slider = Modifier.semantics(mergeDescendants = true) {
        val stepCount = ((through - from) / by).roundToInt()
        progressBarRangeInfo = ProgressBarRangeInfo(value.toFloat(), from.toFloat()..through.toFloat(), (stepCount - 1).coerceAtLeast(0))
        // Compose would say how many percent that is.
        stateDescription = BigDecimal.valueOf(value).stripTrailingZeros().toPlainString()
        if (isEnabled) {
            setProgress { target ->
                val steps = ((target - value) / by).roundToInt()
                turn(if (steps != 0) steps else (target - value).sign.toInt())
            }
        } else {
            disabled()
        }
    }
    val isNamed = node.spokenText() != null
    Column(
        modifier = modifier.then(slider).then(crown).containerPadding(node),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        CompositionLocalProvider(LocalIsSilent provides (LocalIsSilent.current || isNamed)) {
            ColumnChildren(node.children, dispatch)
        }
    }
}

// The value on By's grid from From, within the range. Rounded to nine decimals: steps of 0.1 would otherwise add up to
// values like 0.30000000000000004.
private fun step(value: Double, steps: Int, from: Double, through: Double, by: Double): Double {
    val index = Math.round((value - from) / by) + steps
    val next = (from + index * by).coerceIn(from, through)
    return (next * 1e9).roundToLong() / 1e9
}
