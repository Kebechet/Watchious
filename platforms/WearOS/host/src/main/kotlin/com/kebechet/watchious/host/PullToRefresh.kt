package com.kebechet.watchious.host

import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.PullToRefreshBox
import androidx.wear.compose.material3.PullToRefreshDefaults
import androidx.wear.compose.material3.PullToRefreshState

// A List that the user pulls down at its top to load its rows again (Refreshing in List.cs).
@Composable
internal fun RefreshableList(list: UiNode, dispatch: EventDispatch, content: @Composable () -> Unit) {
    // Around any other list, Material's box would only hold up each fling for a frame.
    if ("refreshing" !in list.events && list.attribute("IsRefreshing") == null) {
        content()
        return
    }

    val refreshes = list.attribute("Refreshes") ?: "0"
    // How many times C# had loaded the rows when the user pulled. It has done so again once it sends another number.
    var refreshesBefore by remember { mutableStateOf<String?>(null) }
    val isRefreshing = list.attribute("IsRefreshing") == "true" || refreshesBefore == refreshes
    val canPull = "refreshing" in list.events && !isRefreshing && LocalIsEnabled.current && !LocalIsPlaceholder.current
    val state = remember { PullToRefreshState() }
    val isAmbient = LocalIsAmbient.current
    var isTouched by remember { mutableStateOf(false) }
    PullToRefreshBox(
        isRefreshing = isRefreshing,
        onRefresh = {
            if (canPull) {
                refreshesBefore = refreshes
                list.dispatch("refreshing", null, dispatch)
            }
        },
        state = state,
        modifier = Modifier.fillMaxSize().noteTouches { isTouched = it },
        indicator = {
            if (!isAmbient) {
                PullToRefreshDefaults.Indicator(
                    state,
                    isRefreshing,
                    Modifier.align(Alignment.TopCenter),
                    // Lighter than Material's, which has the color of a card and can't be seen in front of one.
                    containerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
                )
            }
        },
        // Material's box would let the crown pull too.
        enabled = canPull && isTouched,
    ) {
        content()
    }
}

private fun Modifier.noteTouches(note: (Boolean) -> Unit) = pointerInput(Unit) {
    awaitEachGesture {
        awaitFirstDown(requireUnconsumed = false, pass = PointerEventPass.Initial)
        note(true)
        do {
            val event = awaitPointerEvent(PointerEventPass.Initial)
        } while (event.changes.any { it.pressed })
        note(false)
    }
}
