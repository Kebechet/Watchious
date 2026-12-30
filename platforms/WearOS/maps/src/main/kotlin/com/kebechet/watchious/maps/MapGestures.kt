package com.kebechet.watchious.maps

import android.os.Build
import androidx.compose.animation.core.AnimationState
import androidx.compose.animation.core.animateDecay
import androidx.compose.animation.core.exponentialDecay
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.calculateCentroid
import androidx.compose.foundation.gestures.calculateCentroidSize
import androidx.compose.foundation.gestures.calculatePan
import androidx.compose.foundation.gestures.calculateZoom
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.systemGestureExclusion
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.input.pointer.PointerInputScope
import androidx.compose.ui.input.pointer.changedToUp
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChanged
import androidx.compose.ui.input.pointer.util.VelocityTracker
import androidx.compose.ui.input.pointer.util.addPointerInputChange
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.layout.positionInWindow
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.ScrollAxisRange
import androidx.compose.ui.semantics.horizontalScrollAxisRange
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlin.math.abs
import kotlin.math.ln
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch

// The page still goes back on a swipe that starts here, as Google asks of maps on a watch.
private val EDGE_FOR_GOING_BACK = 24.dp

// Slower than this, in dp a second, the map stops with the finger.
private const val SLOWEST_FLING = 80f

// What a finger does on the map. In dp, as MapSpot.
internal interface MapTouch {
    fun onHeld(isHeld: Boolean)

    fun onMove(right: Double, down: Double)

    // Around a point, from the middle of the map.
    fun onZoom(levels: Double, right: Double, down: Double)

    fun onEnd()

    // Beside the pins.
    fun onTap()

    fun onDoubleTap(right: Double, down: Double)
}

@Composable
internal fun Modifier.mapGestures(touch: MapTouch, canScroll: Boolean, canZoom: Boolean): Modifier {
    val scope = rememberCoroutineScope()
    val fling = remember { arrayOfNulls<Job>(1) }
    val current by rememberUpdatedState(touch)
    val edge = with(LocalDensity.current) { EDGE_FOR_GOING_BACK.toPx() }
    var left by remember { mutableFloatStateOf(0f) }
    return onGloballyPositioned { left = it.positionInWindow().x }
        .then(if (canScroll) Modifier.keepsSystemSwipes { (edge - left).coerceAtLeast(0f) } else Modifier)
        .pointerInput(canZoom) {
            detectTapGestures(
                onTap = { current.onTap() },
                onDoubleTap = if (!canZoom) null else { { point -> fromMiddle(point).let { (right, down) -> current.onDoubleTap(right, down) } } },
            )
        }
        .pointerInput(canScroll, canZoom) {
            detectMoves(
                { current }, canScroll, canZoom,
                isForPage = { it.x + left < edge },
                onDown = { fling[0]?.cancel() },
                onFling = { velocity -> fling[0] = scope.launch { fling(velocity) { current } } },
            )
        }
}

private suspend fun PointerInputScope.detectMoves(
    touch: () -> MapTouch,
    canScroll: Boolean,
    canZoom: Boolean,
    isForPage: (Offset) -> Boolean,
    onDown: () -> Unit,
    onFling: (Offset) -> Unit,
) = awaitEachGesture {
    val down = awaitFirstDown(requireUnconsumed = false)
    if (isForPage(down.position)) {
        return@awaitEachGesture
    }

    onDown()
    touch().onHeld(true)
    val velocity = VelocityTracker().also { it.addPointerInputChange(down) }
    var way = Offset.Zero
    var zoomed = 1f
    var isMoving = false
    var hadTwoFingers = false
    try {
        do {
            val event = awaitPointerEvent()
            // Something around the map has taken it.
            if (event.changes.any { it.isConsumed && it.pressed }) {
                break
            }

            val pan = event.calculatePan()
            val zoom = event.calculateZoom()
            hadTwoFingers = hadTwoFingers || event.changes.count { it.pressed } > 1
            if (!isMoving) {
                way += pan
                zoomed *= zoom
                val spread = abs(1 - zoomed) * event.calculateCentroidSize(useCurrent = false)
                isMoving = (canScroll && way.getDistance() > viewConfiguration.touchSlop) || (canZoom && spread > viewConfiguration.touchSlop)
            }
            if (isMoving) {
                if (canZoom && zoom != 1f) {
                    val (right, below) = fromMiddle(event.calculateCentroid(useCurrent = false))
                    touch().onZoom(ln(zoom.toDouble()) / ln(2.0), right, below)
                }
                // Two fingers that zoom always move a little too.
                if (canScroll && !hadTwoFingers) {
                    touch().onMove((pan.x / density).toDouble(), (pan.y / density).toDouble())
                }
                event.changes.forEach { change ->
                    // The lifted finger too: only that tells how long it had rested before.
                    if (change.positionChanged() || change.changedToUp()) {
                        velocity.addPointerInputChange(change)
                    }
                    if (change.positionChanged()) {
                        change.consume()
                    }
                }
            }
        } while (event.changes.any { it.pressed })
    } finally {
        touch().onHeld(false)
    }

    if (isMoving) {
        val speed = velocity.calculateVelocity().let { Offset(it.x, it.y) / density }
        if (canScroll && !hadTwoFingers && speed.getDistance() > SLOWEST_FLING) onFling(speed) else touch().onEnd()
    }
}

private suspend fun fling(velocity: Offset, touch: () -> MapTouch) {
    val speed = velocity.getDistance()
    var last = 0f
    AnimationState(initialValue = 0f, initialVelocity = speed).animateDecay(exponentialDecay(frictionMultiplier = 2f)) {
        val step = (value - last) / speed
        last = value
        touch().onMove((velocity.x * step).toDouble(), (velocity.y * step).toDouble())
    }
    touch().onEnd()
}

private fun PointerInputScope.fromMiddle(point: Offset): Pair<Double, Double> =
    ((point.x - size.width / 2f) / density).toDouble() to ((point.y - size.height / 2f) / density).toDouble()

// Wear OS closes the app on a swipe to the right where nothing scrolls that way: this says that something does.
private fun Modifier.keepsSystemSwipes(edge: () -> Float): Modifier {
    val modifier = if (Build.VERSION.SDK_INT > Build.VERSION_CODES.TIRAMISU) {
        systemGestureExclusion { Rect(edge(), 0f, it.size.width.toFloat(), it.size.height.toFloat()) }
    } else {
        this
    }
    return modifier.semantics { horizontalScrollAxisRange = ScrollAxisRange(value = { 1f }, maxValue = { 2f }) }
}
