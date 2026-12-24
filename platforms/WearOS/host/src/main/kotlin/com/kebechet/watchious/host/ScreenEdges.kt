package com.kebechet.watchious.host

import android.util.Log
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.unit.dp
import androidx.compose.ui.text.style.TextOverflow
import androidx.wear.compose.foundation.CurvedDirection
import androidx.wear.compose.foundation.CurvedLayout
import androidx.wear.compose.foundation.ScrollInfoProvider
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnState
import androidx.wear.compose.material3.CurvedTextDefaults
import androidx.wear.compose.material3.EdgeButton
import androidx.wear.compose.material3.Icon
import androidx.wear.compose.material3.ScreenScaffold
import androidx.wear.compose.material3.ScrollIndicator
import androidx.wear.compose.material3.Text
import androidx.wear.compose.material3.TimeText
import androidx.wear.compose.material3.curvedText
import androidx.wear.compose.material3.timeTextCurvedText
import androidx.wear.compose.material3.timeTextSeparator

// The Wear-only controls that sit on the round screen's edges (Wear.TimeText, Wear.CurvedText and Wear.EdgeButton in
// C#). Wherever a page puts them, its ScreenScaffold shows them on the edges, and they take no place in the layout.
// A data class, so that a page that rebuilds it with the same nodes doesn't recompose what reads it.
internal data class ScreenEdges(
    val timeText: UiNode?,
    val curvedText: UiNode?,
    val edgeButton: UiNode?,
    // Whether no control around it is disabled.
    val isEdgeButtonEnabled: Boolean = true,
) {
    val isEmpty: Boolean get() = timeText == null && curvedText == null && edgeButton == null

    companion object {
        val None = ScreenEdges(null, null, null)
    }
}

internal val LocalScreenEdges = compositionLocalOf { ScreenEdges.None }

// Apple's own controls (the Apple namespace in C#) have no place on Wear OS.
internal fun UiNode.isAppleOnly(): Boolean = type.startsWith("Apple.")

internal fun UiNode.isScreenEdge(): Boolean = type == "Wear.TimeText" || type == "Wear.CurvedText" || type == "Wear.EdgeButton"

internal fun UiNode.screenEdges(): ScreenEdges {
    var timeText: UiNode? = null
    var curvedText: UiNode? = null
    var edgeButton: UiNode? = null
    var isEdgeButtonEnabled = true
    fun visit(node: UiNode, isParentEnabled: Boolean) {
        if (node.isInvisible()) {
            return
        }
        val isEnabled = isParentEnabled && node.attribute("IsEnabled") != "false"
        when (node.type) {
            "Wear.TimeText" -> timeText = node
            "Wear.CurvedText" -> curvedText = node
            "Wear.EdgeButton" -> {
                edgeButton = node
                isEdgeButtonEnabled = isEnabled
            }
        }
        node.children.forEach { visit(it, isEnabled) }
    }
    children.forEach { visit(it, isParentEnabled = true) }
    return ScreenEdges(timeText, curvedText, edgeButton, isEdgeButtonEnabled)
}

// Whether a page draws its own ScreenScaffold, which shows the edges; another page gets one from the navigation stack.
internal fun UiNode.hasScreenScaffold(): Boolean =
    !isInvisible() && (type == "List" || type == "ScrollView" || children.any { it.hasScreenScaffold() })

@Composable
internal fun EdgesScreenScaffold(
    state: TransformingLazyColumnState,
    crown: ScreenCrown,
    dispatch: EventDispatch,
    content: @Composable BoxScope.(PaddingValues) -> Unit,
) {
    val edges = LocalScreenEdges.current
    val edgeButton = edges.edgeButton
    KeepListCrown(crown, hasEdgeButton = edgeButton != null)
    if (edgeButton == null) {
        ScreenScaffold(scrollState = state, timeText = edges.timeTextSlot()) { padding -> Edges(edges, padding, content) }
    } else {
        ScreenScaffold(
            scrollState = state,
            edgeButton = { ScreenEdgeButton(edgeButton, edges.isEdgeButtonEnabled, dispatch) },
            timeText = edges.timeTextSlot(),
        ) { padding -> Edges(edges, padding, content) }
    }
}

// A ScrollState's scroll information, which Wear Compose's own provider gives without the space below the content. ScreenScaffold
// makes the edge button as high as that space, so it would never show (https://github.com/Kebechet/Watchious/issues/227).
private class EdgeScrollInfo(state: ScrollState, private val spaceBelowContent: () -> Int) : ScrollInfoProvider by ScrollInfoProvider(state) {
    override val lastItemOffset: Float
        get() = spaceBelowContent().coerceAtLeast(0).toFloat()
}

// crown is null for a page that doesn't scroll, which has no scroll indicator either. spaceBelowContent is what the content
// leaves free above the screen's bottom edge, in pixels.
@Composable
internal fun EdgesScreenScaffold(
    state: ScrollState,
    crown: ScreenCrown?,
    spaceBelowContent: () -> Int,
    dispatch: EventDispatch,
    content: @Composable BoxScope.(PaddingValues) -> Unit,
) {
    val edges = LocalScreenEdges.current
    val edgeButton = edges.edgeButton
    if (crown != null) {
        KeepListCrown(crown, hasEdgeButton = edgeButton != null)
    }
    val scrollIndicator: (@Composable BoxScope.() -> Unit)? = if (crown != null) {
        { ScrollIndicator(state) }
    } else {
        null
    }
    if (edgeButton == null) {
        ScreenScaffold(scrollState = state, timeText = edges.timeTextSlot(), scrollIndicator = scrollIndicator) { padding ->
            Edges(edges, padding, content)
        }
    } else {
        val currentSpaceBelowContent by rememberUpdatedState(spaceBelowContent)
        ScreenScaffold(
            scrollInfoProvider = remember(state) { EdgeScrollInfo(state) { currentSpaceBelowContent() } },
            edgeButton = { ScreenEdgeButton(edgeButton, edges.isEdgeButtonEnabled, dispatch) },
            timeText = edges.timeTextSlot(),
            scrollIndicator = scrollIndicator,
        ) { padding -> Edges(edges, padding, content) }
    }
}

// A page without a List or ScrollView: the edges around its content, which doesn't scroll, and so keeps clear of the
// edge button.
@Composable
internal fun EdgesPage(dispatch: EventDispatch, content: @Composable () -> Unit) {
    val hasEdgeButton = LocalScreenEdges.current.edgeButton != null
    val screenHeight = LocalWindowInfo.current.containerSize.height
    EdgesScreenScaffold(rememberScrollState(), crown = null, spaceBelowContent = { screenHeight }, dispatch) { padding ->
        val bottom = if (hasEdgeButton) padding.calculateBottomPadding() else 0.dp
        Box(modifier = Modifier.fillMaxSize().padding(bottom = bottom)) {
            content()
        }
    }
}

// Adding or removing the edge button moves the content into the other ScreenScaffold, and the list's crown focus
// doesn't come along: the list asks for the crown again, unless a control has it.
@Composable
private fun KeepListCrown(crown: ScreenCrown, hasEdgeButton: Boolean) {
    LaunchedEffect(hasEdgeButton) {
        if (crown.control == null) {
            crown.focusRequester.requestFocus()
        }
    }
}

// The curved text and the edge button share the bottom edge, so the edge button wins.
@Composable
private fun Edges(edges: ScreenEdges, padding: PaddingValues, content: @Composable BoxScope.(PaddingValues) -> Unit) {
    Box(modifier = Modifier.fillMaxSize()) {
        // A List inside a ScrollView has a ScreenScaffold of its own, which mustn't show the edges a second time.
        CompositionLocalProvider(LocalScreenEdges provides ScreenEdges.None) {
            content(padding)
        }
        val curvedText = edges.curvedText
        if (curvedText != null && edges.edgeButton == null) {
            ScreenCurvedText(curvedText)
        } else if (curvedText != null) {
            LaunchedEffect(curvedText) {
                Log.w(LOG_TAG, "Wear.CurvedText and Wear.EdgeButton share the bottom edge; the curved text isn't shown")
            }
        }
    }
}

private fun ScreenEdges.timeTextSlot(): (@Composable () -> Unit)? {
    val node = timeText ?: return null
    return { ScreenTimeText(node) }
}

@Composable
private fun ScreenTimeText(node: UiNode) {
    val text = node.attribute("Text")
    TimeText { time ->
        if (!text.isNullOrEmpty()) {
            curvedText(text)
            timeTextSeparator()
        }
        timeTextCurvedText(time)
    }
}

// Along the bottom edge, read from left to right.
@Composable
private fun ScreenCurvedText(node: UiNode) {
    CurvedLayout(
        modifier = Modifier.fillMaxSize(),
        anchor = 90f,
        angularDirection = CurvedDirection.Angular.Reversed,
    ) {
        // The edge doesn't scroll, so the text may take the wider sweep of static content; beyond it, an ellipsis.
        curvedText(
            text = node.attribute("Text").orEmpty(),
            maxSweepAngle = CurvedTextDefaults.StaticContentMaxSweepAngle,
            overflow = TextOverflow.Ellipsis,
        )
    }
}

@Composable
private fun ScreenEdgeButton(node: UiNode, isEnabled: Boolean, dispatch: EventDispatch) {
    EdgeButton(
        onClick = { node.dispatch("click", null, dispatch) },
        enabled = isEnabled,
    ) {
        val icon = node.attribute("Icon")?.let(::watchiousIcon)
        if (icon != null) {
            Icon(imageVector = icon, contentDescription = node.attribute("Text"))
        } else {
            Text(node.attribute("Text").orEmpty())
        }
    }
}
