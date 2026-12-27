package com.kebechet.watchious.host

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.CubicBezierEasing
import androidx.compose.animation.core.Easing
import androidx.compose.animation.core.FiniteAnimationSpec
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.State
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.snapshots.Snapshot
import androidx.compose.ui.MotionDurationScale
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.unit.IntOffset
import androidx.wear.compose.foundation.LocalReduceMotion
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.MotionScheme
import kotlin.math.PI
import kotlin.math.pow
import kotlin.math.roundToInt

// How a control gets to its new look (View.Animation in C#). The curves are SwiftUI's, so both watches move alike. With the watch's
// setting for less motion, and on the dimmed screen, everything changes at once.

private val EASE_IN = CubicBezierEasing(0.42f, 0f, 1f, 1f)
private val EASE_OUT = CubicBezierEasing(0f, 0f, 0.58f, 1f)
private val EASE_IN_OUT = CubicBezierEasing(0.42f, 0f, 0.58f, 1f)

// Animation.Default in C#.
private const val DEFAULT_SECONDS = 0.5f
internal val DEFAULT_ANIMATION: FiniteAnimationSpec<Float> = springOf(DEFAULT_SECONDS, bounce = 0f)
internal val DEFAULT_MOVE: FiniteAnimationSpec<IntOffset> = spring(stiffness = stiffness(DEFAULT_SECONDS), visibilityThreshold = IntOffset(1, 1))

@Composable
internal fun UiNode.animation(name: String = "Animation"): FiniteAnimationSpec<Float>? {
    val value = attribute(name) ?: return null
    return remember(value) { parseAnimation(name, value) }
}

// Wear OS 5 keeps its setting for less motion from apps for a newer Android version, and Wear Compose then takes it as off. But the watch
// also gives animations no time then, which every app may know. This tells it to Wear Compose's own controls, too.
@Composable
internal fun WithLessMotion(content: @Composable () -> Unit) {
    val scope = rememberCoroutineScope()
    val timeScale = remember { scope.coroutineContext[MotionDurationScale] }
    CompositionLocalProvider(LocalReduceMotion provides (LocalReduceMotion.current || timeScale?.scaleFactor == 0f), content = content)
}

@Composable
internal fun canMove(): Boolean = !LocalReduceMotion.current && !LocalIsAmbient.current

// "EaseInOut 4", or "Spring 0.5 0" with its bounce.
internal fun UiNode.parseAnimation(name: String, value: String): FiniteAnimationSpec<Float> {
    val parts = value.split(' ')
    val seconds = parts.getOrNull(1)?.toFloatOrNull()
    if (seconds != null) {
        when (parts[0]) {
            "Linear" -> return easing(seconds, LinearEasing)
            "EaseIn" -> return easing(seconds, EASE_IN)
            "EaseOut" -> return easing(seconds, EASE_OUT)
            "EaseInOut" -> return easing(seconds, EASE_IN_OUT)
            "Spring" -> return springOf(seconds, bounce = parts.getOrNull(2)?.toFloatOrNull() ?: 0f)
        }
    }
    reportUnknownValue(value, name, type)
    return DEFAULT_ANIMATION
}

private fun easing(seconds: Float, easing: Easing): FiniteAnimationSpec<Float> = tween((seconds * 1000).roundToInt(), easing = easing)

private fun springOf(seconds: Float, bounce: Float): FiniteAnimationSpec<Float> =
    spring(dampingRatio = 1 - bounce, stiffness = stiffness(seconds), visibilityThreshold = 0.001f)

private fun stiffness(seconds: Float): Float = (2 * PI / seconds).pow(2).toFloat()

// A value on its way from the last one to the one that the page has now.
internal class Move<T>(
    private val from: T,
    val to: T,
    private val isAmbient: Boolean,
    // Null for one that is there at once.
    private val animation: FiniteAnimationSpec<Float>?,
    private val between: (T, T, Float) -> T,
) {
    private val progress = if (animation == null) null else Animatable(0f)

    val value: T
        get() {
            val share = progress?.value ?: 1f
            return if (share == 1f) to else between(from, to, share)
        }

    val isAnimated: Boolean
        get() = animation != null

    suspend fun run(canMove: Boolean) {
        if (canMove && animation != null) progress?.animateTo(1f, animation) else progress?.snapTo(1f)
    }

    // From where it is, also when it is still on its way. What the dimmed screen alone has changed is there at once.
    fun next(target: T, isAmbient: Boolean, animation: FiniteAnimationSpec<Float>?): Move<T> =
        Move(Snapshot.withoutReadObservation { value }, target, isAmbient, if (isAmbient == this.isAmbient) animation else null, between)
}

private class LastMove<T>(var move: Move<T>)

@Composable
internal fun <T> rememberMove(
    target: T,
    animation: FiniteAnimationSpec<Float>?,
    between: (T, T, Float) -> T,
    // Where it is when it is remembered for the first time. Without one it is there already.
    from: T? = null,
): Move<T> {
    val isAmbient = LocalIsAmbient.current
    val canMove = canMove()
    val last = remember {
        val start = from ?: target
        LastMove(Move(start, start, isAmbient, animation = null, between))
    }
    val move = remember(target) {
        if (last.move.to != target) {
            last.move = last.move.next(target, isAmbient, if (canMove) animation else null)
        }
        last.move
    }
    if (move.isAnimated) {
        LaunchedEffect(move, canMove) { move.run(canMove) }
    }
    return move
}

internal fun between(from: Float, to: Float, progress: Float): Float = from + (to - from) * progress

// Where one of them isn't set there is nothing in between.
internal fun between(from: Float?, to: Float?, progress: Float): Float? = if (from == null || to == null) to else between(from, to, progress)

// A spring that bounces goes past its end, but a color can't.
internal fun between(from: Color?, to: Color?, progress: Float): Color? = if (from == null || to == null) to else lerp(from, to, progress.coerceIn(0f, 1f))

// Material's progress indicators would animate each new value again, also while it is on its way already, and on the dimmed screen.
private object NoMotion : MotionScheme {
    override fun <T> defaultSpatialSpec(): FiniteAnimationSpec<T> = snap()

    override fun <T> fastSpatialSpec(): FiniteAnimationSpec<T> = snap()

    override fun <T> slowSpatialSpec(): FiniteAnimationSpec<T> = snap()

    override fun <T> defaultEffectsSpec(): FiniteAnimationSpec<T> = snap()

    override fun <T> fastEffectsSpec(): FiniteAnimationSpec<T> = snap()

    override fun <T> slowEffectsSpec(): FiniteAnimationSpec<T> = snap()
}

@Composable
internal fun WithoutOwnMotion(indicator: @Composable () -> Unit) = MaterialTheme(motionScheme = NoMotion, content = indicator)

// Without an Animation it moves as Material's do.
@Composable
internal fun rememberProgress(node: UiNode, value: Float?, isBar: Boolean): State<Move<Float?>> {
    val scheme = MaterialTheme.motionScheme
    val animation = node.animation() ?: if (isBar) scheme.defaultEffectsSpec() else scheme.slowEffectsSpec()
    return rememberUpdatedState(rememberMove(value, animation, ::between))
}

@Composable
internal fun UiNode.animated(color: Color?): Color? = rememberMove(color, animation(), ::between).value
