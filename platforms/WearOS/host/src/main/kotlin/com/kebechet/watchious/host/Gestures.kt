package com.kebechet.watchious.host

import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.waitForUpOrCancellation
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.AwaitPointerEventScope
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.PointerEventTimeoutCancellationException
import androidx.compose.ui.input.pointer.PointerInputChange
import androidx.compose.ui.input.pointer.PointerInputScope
import androidx.compose.ui.input.pointer.changedToUpIgnoreConsumed
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.disabled
import androidx.compose.ui.semantics.onClick
import androidx.compose.ui.semantics.onLongClick
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlin.math.abs

// The directions (SwipeDirection.cs) that what is around a control uses itself: it scrolls, turns tabs or goes back.
internal val LocalTakenSwipes = compositionLocalOf { setOf("Right") }

private val SWIPE_LENGTH = 24.dp

// The taps, long presses and swipes that a page listens to on any control (View.cs). Compose's combinedClickable would also take the taps
// of a control that listens to long presses only, which are for what is around it.
@Composable
internal fun Modifier.gestures(node: UiNode, dispatch: EventDispatch): Modifier {
    val isTapped = "tapped" in node.events
    val isLongPressed = "longpressed" in node.events
    val isSwiped = "swiped" in node.events
    val requiredTaps = if (isTapped) node.attribute("NumberOfTapsRequired")?.toIntOrNull() ?: 1 else 1
    if (!LocalIsEnabled.current) {
        return this
    }

    val takenSwipes = LocalTakenSwipes.current
    val haptics = LocalHapticFeedback.current
    return this
        .then(if (isSwiped) Modifier.pointerInput(node, takenSwipes, dispatch) { detectSwipes(takenSwipes) { node.dispatch("swiped", it, dispatch) } } else Modifier)
        .then(
            if (isLongPressed) {
                Modifier.pointerInput(node, dispatch) {
                    detectLongPresses {
                        haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                        node.dispatch("longpressed", null, dispatch)
                    }
                }
            } else {
                Modifier
            },
        )
        .then(
            if (isTapped) {
                Modifier.pointerInput(node, requiredTaps, dispatch) { detectTaps(requiredTaps) { node.dispatch("tapped", null, dispatch) } }
            } else {
                Modifier
            },
        )
}

// What TalkBack does instead of a tap and a long press. Around the control's own accessibility, which may clear what is in it.
@Composable
internal fun Modifier.gestureActions(node: UiNode, dispatch: EventDispatch): Modifier {
    val isTapped = "tapped" in node.events
    val isLongPressed = "longpressed" in node.events
    if ((!isTapped && !isLongPressed) || node.attribute("IsAccessibilityHidden") == "true") {
        return this
    }

    val isEnabled = LocalIsEnabled.current
    return semantics(mergeDescendants = isTapped && !node.fillsPage()) {
        if (!isEnabled) {
            disabled()
        }
        if (isTapped) {
            role = Role.Button
            onClick {
                node.dispatch("tapped", null, dispatch)
                true
            }
        }
        if (isLongPressed) {
            onLongClick {
                node.dispatch("longpressed", null, dispatch)
                true
            }
        }
    }
}

private suspend fun PointerInputScope.detectTaps(requiredTaps: Int, onTapped: () -> Unit) = awaitEachGesture {
    var down = awaitFirstDown()
    var taps = 0
    while (true) {
        val up = waitForUpOrCancellation() ?: return@awaitEachGesture
        if ((up.position - down.position).getDistance() > viewConfiguration.touchSlop) {
            return@awaitEachGesture
        }
        up.consume()
        taps++
        if (taps >= requiredTaps) {
            onTapped()
            return@awaitEachGesture
        }
        down = withTimeoutOrNull(viewConfiguration.doubleTapTimeoutMillis) { awaitFirstDown() } ?: return@awaitEachGesture
    }
}

// Of controls in each other, the one in the middle gets the long press: it sees the finger first.
private var isPressTaken = false

private suspend fun PointerInputScope.detectLongPresses(onLongPressed: () -> Unit) = awaitEachGesture {
    // Also one that a Button in the control or the control itself takes for a click.
    val down = awaitFirstDown(requireUnconsumed = false)
    if (isPressTaken) {
        return@awaitEachGesture
    }
    isPressTaken = true
    val isLongPress = try {
        staysDown(down)
    } finally {
        isPressTaken = false
    }
    if (isLongPress) {
        onLongPressed()
        // Before the controls in it, so that a Button there isn't clicked.
        while (true) {
            val event = awaitPointerEvent(PointerEventPass.Initial)
            event.changes.forEach { it.consume() }
            if (event.changes.all { it.changedToUpIgnoreConsumed() }) {
                return@awaitEachGesture
            }
        }
    }
}

private suspend fun AwaitPointerEventScope.staysDown(down: PointerInputChange): Boolean {
    try {
        withTimeout(viewConfiguration.longPressTimeoutMillis) {
            // The rest of the down itself, which a Button in the control has already consumed.
            awaitPointerEvent(PointerEventPass.Final)
            var isDown = true
            while (isDown) {
                // After the page around the control, which scrolls with a finger that moves.
                val change = awaitPointerEvent(PointerEventPass.Final).changes.firstOrNull { it.id == down.id }
                isDown = change != null && change.pressed && !change.isConsumed && (change.position - down.position).getDistance() <= viewConfiguration.touchSlop
            }
        }
        return false
    } catch (_: PointerEventTimeoutCancellationException) {
        return true
    }
}

private suspend fun PointerInputScope.detectSwipes(takenSwipes: Set<String>, onSwiped: (String) -> Unit) = awaitEachGesture {
    val down = awaitFirstDown(requireUnconsumed = false)
    var direction: String? = null
    while (true) {
        val change = awaitPointerEvent().changes.firstOrNull { it.id == down.id }
        // A control in this one uses the movement itself.
        if (change == null || (change.isConsumed && change.pressed)) {
            return@awaitEachGesture
        }
        val movement = change.position - down.position
        if (direction == null && maxOf(abs(movement.x), abs(movement.y)) > viewConfiguration.touchSlop) {
            direction = directionOf(movement)
            if (direction in takenSwipes) {
                return@awaitEachGesture
            }
        }
        if (direction != null) {
            // Now a Button under the finger isn't clicked, and nothing around this control moves.
            change.consume()
        }
        if (!change.pressed) {
            if (direction != null && direction == directionOf(movement) && maxOf(abs(movement.x), abs(movement.y)) >= SWIPE_LENGTH.toPx()) {
                onSwiped(direction)
            }
            return@awaitEachGesture
        }
    }
}

private fun directionOf(movement: Offset): String = when {
    abs(movement.x) > abs(movement.y) -> if (movement.x > 0) "Right" else "Left"
    else -> if (movement.y > 0) "Down" else "Up"
}
