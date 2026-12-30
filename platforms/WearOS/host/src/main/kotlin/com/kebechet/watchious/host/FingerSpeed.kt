package com.kebechet.watchious.host

import androidx.compose.ui.input.pointer.AwaitPointerEventScope
import androidx.compose.ui.input.pointer.changedToUpIgnoreConsumed
import androidx.compose.ui.input.pointer.util.VelocityTracker
import androidx.compose.ui.input.pointer.util.addPointerInputChange
import androidx.compose.ui.unit.Velocity

// Right after horizontalDrag, which doesn't report the lifted finger. Only that tells the tracker that the finger had rested before, as a finger
// that doesn't move sends nothing.
internal fun AwaitPointerEventScope.velocityOfLiftedFinger(tracker: VelocityTracker): Velocity {
    currentEvent.changes.filter { it.changedToUpIgnoreConsumed() }.forEach(tracker::addPointerInputChange)
    return tracker.calculateVelocity()
}
