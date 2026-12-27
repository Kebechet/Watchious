package com.kebechet.watchious.host

import androidx.compose.animation.core.FiniteAnimationSpec
import androidx.compose.animation.core.withInfiniteAnimationFrameNanos
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.unit.dp
import kotlin.math.PI
import kotlin.math.cos

// A control that is drawn larger, turned or away from its place (View.Scale, Rotation, TranslationX and TranslationY in C#), and what it
// does again and again (View.RepeatingAnimation). Its place in the layout stays as it is.

private val NO_TRANSFORM = floatArrayOf(1f, 0f, 0f, 0f)
private const val NANOS_PER_SECOND = 1_000_000_000f

private class TransformState {
    var isShown = false
    var isUsed = false
}

@Composable
internal fun UiNode.transform(): Modifier {
    val value = attribute("Transform")
    val state = remember { TransformState() }
    // Most controls never have one. One that has lost it goes back with its Animation.
    val isFirst = !state.isUsed && state.isShown
    state.isShown = true
    if (value == null && !state.isUsed) {
        return Modifier
    }
    state.isUsed = true

    val target = remember(value) { parseTransform(value) }
    val scale = rememberMove(target[0], motion("Scale"), ::between, from = if (isFirst) 1f else null)
    val rotation = rememberMove(target[1], motion("Rotation"), ::between, from = if (isFirst) 0f else null)
    val translation = motion("Translation")
    val x = rememberMove(target[2], translation, ::between, from = if (isFirst) 0f else null)
    val y = rememberMove(target[3], translation, ::between, from = if (isFirst) 0f else null)
    return Modifier.graphicsLayer {
        scaleX = scale.value
        scaleY = scale.value
        rotationZ = rotation.value
        translationX = x.value.dp.toPx()
        translationY = y.value.dp.toPx()
    }
}

// "1.5 90 0 -10": the scale, the rotation in degrees and the translation.
private fun UiNode.parseTransform(value: String?): FloatArray {
    if (value == null) {
        return NO_TRANSFORM
    }
    val numbers = value.split(' ').mapNotNull { it.toFloatOrNull() }
    if (numbers.size != NO_TRANSFORM.size) {
        reportUnknownValue(value, "Transform", type)
        return NO_TRANSFORM
    }
    return numbers.toFloatArray()
}

// How C#'s ScaleToAsync and the others get there: "Scale Linear 0.25, Rotation Spring 0.5 0". Else it is the control's Animation.
@Composable
internal fun UiNode.motion(kind: String): FiniteAnimationSpec<Float>? {
    val value = attribute("Motion") ?: return animation()
    val own = remember(value, kind) {
        value.split(", ").firstOrNull { it.startsWith("$kind ") }?.let { parseAnimation("Motion", it.substringAfter(' ')) }
    }
    return own ?: animation()
}

// "Pulse 1 1.2": its kind, the seconds of a round, and how large or visible the control is halfway.
private class RepeatingAnimation(val kind: String, val seconds: Float, val amount: Float)

// In the layer only, so that nothing is composed or measured again. The frames end with the page, and while the app isn't shown.
@Composable
internal fun UiNode.repeatingAnimation(): Modifier {
    val value = attribute("RepeatingAnimation") ?: return Modifier
    val animation = remember(value) { parseRepeatingAnimation(value) }
    if (animation == null || !canMove()) {
        return Modifier
    }

    val round = remember(animation.kind) { mutableFloatStateOf(0f) }
    // Another pace goes on from where the round is: a heart that beats faster doesn't start again.
    val seconds by rememberUpdatedState(animation.seconds)
    LaunchedEffect(round) {
        var last = withInfiniteAnimationFrameNanos { it }
        while (true) {
            withInfiniteAnimationFrameNanos {
                round.floatValue = (round.floatValue + (it - last) / NANOS_PER_SECOND / seconds) % 1f
                last = it
            }
        }
    }
    return Modifier.graphicsLayer {
        // From 0 to 1 and back, slower at both ends.
        val share = (1 - cos(2 * PI.toFloat() * round.floatValue)) / 2
        when (animation.kind) {
            "Pulse" -> {
                scaleX = between(1f, animation.amount, share)
                scaleY = scaleX
            }
            "Fade" -> alpha = between(1f, animation.amount, share).coerceIn(0f, 1f)
            "Spin" -> rotationZ = 360 * round.floatValue
        }
    }
}

private fun UiNode.parseRepeatingAnimation(value: String): RepeatingAnimation? {
    val parts = value.split(' ')
    val seconds = parts.getOrNull(1)?.toFloatOrNull()
    if (parts[0] !in setOf("Pulse", "Fade", "Spin") || seconds == null) {
        reportUnknownValue(value, "RepeatingAnimation", type)
        return null
    }
    return RepeatingAnimation(parts[0], seconds, parts.getOrNull(2)?.toFloatOrNull() ?: 1f)
}
