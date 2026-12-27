package com.kebechet.watchious.host

import androidx.compose.animation.core.Spring
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.spring
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Velocity
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.CircularProgressIndicator
import androidx.wear.compose.material3.CircularProgressIndicatorDefaults
import androidx.wear.compose.material3.MaterialTheme

// A List that the user pulls down at its top to load its rows again (Refreshing in List.cs). Material's PullToRefreshBox replaces it, once
// the host is on Wear Compose 1.8: https://github.com/Kebechet/Watchious/issues/106. The distances are Material's.
@Composable
internal fun RefreshableList(list: UiNode, dispatch: EventDispatch, content: @Composable () -> Unit) {
    val refreshes = list.attribute("Refreshes") ?: "0"
    // How many times C# had loaded the rows when the user pulled. It has done so again once it sends another number.
    var refreshesBefore by remember { mutableStateOf<String?>(null) }
    val isRefreshing = list.attribute("IsRefreshing") == "true" || refreshesBefore == refreshes
    val canPull = "refreshing" in list.events && !isRefreshing && LocalIsEnabled.current && !LocalIsPlaceholder.current
    val length = with(LocalDensity.current) { PULL_LENGTH.toPx() }
    val pull = remember(length) { Pull(length) }
    SideEffect {
        pull.onRelease = if (canPull) {
            {
                refreshesBefore = refreshes
                list.dispatch("refreshing", null, dispatch)
            }
        } else {
            null
        }
    }
    val place = animateFloatAsState(
        targetValue = if (isRefreshing) 1f else pull.share,
        animationSpec = if (pull.isPulling) snap() else spring(stiffness = Spring.StiffnessMediumLow),
        label = "refresh",
    )
    val isShown by remember { derivedStateOf { place.value > 0f } }
    Box(Modifier.fillMaxSize().noteTouches(pull).nestedScroll(pull)) {
        content()
        if (isShown && !LocalIsAmbient.current) {
            RefreshIndicator(isRefreshing) { place.value }
        }
    }
}

@Composable
private fun BoxScope.RefreshIndicator(isRefreshing: Boolean, place: () -> Float) {
    Box(
        modifier = Modifier
            .align(Alignment.TopCenter)
            .graphicsLayer { translationY = place() * INDICATOR_BOTTOM.toPx() - size.height }
            .size(INDICATOR_SIZE)
            // Lighter than Material's, which has the color of a card and can't be seen in front of one.
            .background(MaterialTheme.colorScheme.surfaceContainerHigh, CircleShape),
        contentAlignment = Alignment.Center,
    ) {
        if (isRefreshing) {
            CircularProgressIndicator(Modifier.size(RING_SIZE).semantics { progressBarRangeInfo = ProgressBarRangeInfo.Indeterminate })
        } else {
            CircularProgressIndicator(
                progress = { place().coerceAtMost(1f) },
                modifier = Modifier.size(RING_SIZE),
                strokeWidth = CircularProgressIndicatorDefaults.IndeterminateStrokeWidth,
            )
        }
    }
}

private fun Modifier.noteTouches(pull: Pull) = pointerInput(pull) {
    awaitEachGesture {
        awaitFirstDown(requireUnconsumed = false, pass = PointerEventPass.Initial)
        pull.isTouched = true
        do {
            val event = awaitPointerEvent(PointerEventPass.Initial)
        } while (event.changes.any { it.pressed })
        pull.isTouched = false
    }
}

// Takes what the list leaves over of a finger's way down, as it is at its top.
private class Pull(private val length: Float) : NestedScrollConnection {
    // A turn of the crown scrolls as UserInput too.
    var isTouched = false

    // Null when a pull does nothing.
    var onRelease: (() -> Unit)? = null
    private var way by mutableFloatStateOf(0f)

    val isPulling: Boolean
        get() = way > 0f

    // 1 is far enough. Further on the indicator follows the finger more and more slowly.
    val share: Float
        get() = (way / length).let { if (it <= 1f) it else 2f - 1f / it }

    override fun onPreScroll(available: Offset, source: NestedScrollSource): Offset =
        if (isPulling && available.y < 0f && source == NestedScrollSource.UserInput) pullBy(available.y) else Offset.Zero

    override fun onPostScroll(consumed: Offset, available: Offset, source: NestedScrollSource): Offset =
        if (onRelease != null && isTouched && available.y > 0f && source == NestedScrollSource.UserInput) pullBy(available.y) else Offset.Zero

    override suspend fun onPreFling(available: Velocity): Velocity {
        if (!isPulling) {
            return Velocity.Zero
        }
        if (way >= length) {
            onRelease?.invoke()
        }
        way = 0f
        return available
    }

    private fun pullBy(distance: Float): Offset {
        val before = way
        way = (way + distance).coerceAtLeast(0f)
        return Offset(0f, way - before)
    }
}

// Of the finger.
private val PULL_LENGTH = 68.dp

// Below the time.
private val INDICATOR_BOTTOM = 68.dp
private val INDICATOR_SIZE = 40.dp
private val RING_SIZE = 24.dp
