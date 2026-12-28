package com.kebechet.watchious.host

import android.util.Log
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.gestures.ScrollableState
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
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.unit.dp
import androidx.compose.ui.text.style.TextOverflow
import androidx.wear.compose.foundation.CurvedDirection
import androidx.wear.compose.foundation.CurvedLayout
import androidx.wear.compose.foundation.LocalScreenIsActive
import androidx.wear.compose.foundation.ScrollInfoProvider
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnState
import androidx.wear.compose.material3.CurvedTextDefaults
import androidx.wear.compose.material3.ScreenScaffold
import androidx.wear.compose.material3.ScrollIndicator
import androidx.wear.compose.material3.TimeText
import androidx.wear.compose.material3.curvedText
import androidx.wear.compose.material3.timeTextCurvedText
import androidx.wear.compose.material3.timeTextSeparator
import kotlinx.coroutines.delay

// What a page shows on the screen's edges and around its content, wherever it puts it: Wear.TimeText, Wear.CurvedText and its toolbar
// items (ToolbarItem in C#), the main one of which is the edge button. They take no place in the layout. And its title, which is the
// header of what it scrolls; a page that doesn't scroll shows none, as the time has its place.
// A data class, so that a page that rebuilds it with the same nodes doesn't recompose what reads it.
internal data class ScreenEdges(
    val timeText: UiNode?,
    val curvedText: UiNode?,
    val toolbar: Toolbar,
    val title: String? = null,
) {
    val titleRow: ListItem? = title?.let { text ->
        val header = UiNode(TITLE_ROW_ID, "SectionHeader")
        header.children += UiNode(TITLE_TEXT_ID, UiNode.TEXT_TYPE).also { it.text = text }
        ListItem(header, isEnabled = true)
    }

    val isEmpty: Boolean get() = timeText == null && curvedText == null && toolbar.primary == null

    // A tab's edges on its page, which has some for all of its tabs. The tab's own come first.
    fun within(page: ScreenEdges): ScreenEdges =
        ScreenEdges(timeText ?: page.timeText, curvedText ?: page.curvedText, Toolbar.of(toolbar.items + page.toolbar.items), title ?: page.title)

    companion object {
        val None = ScreenEdges(null, null, Toolbar.None)
    }
}

// Which no control from C# has, nor a toolbar's row.
private const val TITLE_ROW_ID = -3
private const val TITLE_TEXT_ID = -4

internal val LocalScreenEdges = compositionLocalOf { ScreenEdges.None }

internal fun UiNode.isScreenEdge(): Boolean = type == "Wear.TimeText" || type == "Wear.CurvedText" || type == "ToolbarItem"

internal fun UiNode.screenEdges(): ScreenEdges {
    var timeText: UiNode? = null
    var curvedText: UiNode? = null
    val toolbarItems = mutableListOf<ToolbarItem>()
    fun visit(node: UiNode, isParentEnabled: Boolean) {
        // Each tab has its own. And the rows of a Virtualize come and go while the user scrolls.
        if (node.isInvisible() || node.type == "TabView" || node.type == "Virtualize") {
            return
        }
        val isEnabled = isParentEnabled && node.attribute("IsEnabled") != "false"
        when (node.type) {
            "Wear.TimeText" -> timeText = node
            "Wear.CurvedText" -> curvedText = node
            "ToolbarItem" -> toolbarItems += ToolbarItem(node, isEnabled)
        }
        node.children.forEach { visit(it, isEnabled) }
    }
    children.forEach { visit(it, isParentEnabled = true) }
    return ScreenEdges(timeText, curvedText, Toolbar.of(toolbarItems), attribute("Title"))
}

// Whether a page draws its own ScreenScaffold, which shows the edges; another page gets one from the navigation stack.
internal fun UiNode.hasScreenScaffold(): Boolean = !isInvisible() && (fillsPage() || children.any { it.hasScreenScaffold() })

// Compose can't tell how large these want to be: they take all there is.
internal fun UiNode.fillsPage(): Boolean = type == "List" || type == "ScrollView" || type == "TabView"

@Composable
internal fun EdgesScreenScaffold(
    state: TransformingLazyColumnState,
    crown: ScreenCrown,
    dispatch: EventDispatch,
    content: @Composable BoxScope.(PaddingValues) -> Unit,
) {
    val edges = LocalScreenEdges.current
    val primary = edges.toolbar.primary
    TakeCrown(crown, primary != null)
    val scrollIndicator: @Composable BoxScope.() -> Unit = { ScrollIndicatorSlot(state) { ScrollIndicator(state) } }
    if (primary == null) {
        ScreenScaffold(scrollState = state, timeText = edges.timeTextSlot(), scrollIndicator = scrollIndicator) { padding ->
            Edges(edges, padding, content)
        }
    } else {
        ScreenScaffold(
            scrollState = state,
            edgeButton = { PrimaryButton(primary, dispatch) },
            timeText = edges.timeTextSlot(),
            scrollIndicator = scrollIndicator,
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
    val primary = edges.toolbar.primary
    if (crown != null) {
        TakeCrown(crown, primary != null)
    }
    val scrollIndicator: (@Composable BoxScope.() -> Unit)? = if (crown != null) {
        { ScrollIndicatorSlot(state) { ScrollIndicator(state) } }
    } else {
        null
    }
    if (primary == null) {
        ScreenScaffold(scrollState = state, timeText = edges.timeTextSlot(), scrollIndicator = scrollIndicator) { padding ->
            Edges(edges, padding, content)
        }
    } else {
        val currentSpaceBelowContent by rememberUpdatedState(spaceBelowContent)
        ScreenScaffold(
            scrollInfoProvider = remember(state) { EdgeScrollInfo(state) { currentSpaceBelowContent() } },
            edgeButton = { PrimaryButton(primary, dispatch) },
            timeText = edges.timeTextSlot(),
            scrollIndicator = scrollIndicator,
        ) { padding -> Edges(edges, padding, content) }
    }
}

// A page without a List or ScrollView: the edges around its content, which doesn't scroll, and so keeps clear of the
// edge button, and over what is behind it.
@Composable
internal fun EdgesPage(dispatch: EventDispatch, behind: @Composable () -> Unit = {}, content: @Composable () -> Unit) {
    val hasEdgeButton = LocalScreenEdges.current.toolbar.primary != null
    val screenHeight = LocalWindowInfo.current.containerSize.height
    EdgesScreenScaffold(rememberScrollState(), crown = null, spaceBelowContent = { screenHeight }, dispatch) { padding ->
        val bottom = if (hasEdgeButton) padding.calculateBottomPadding() else 0.dp
        behind()
        Box(modifier = Modifier.fillMaxSize().padding(bottom = bottom)) {
            content()
        }
    }
}

// In a TabView's tab the list's scroll indicator has the place of the page indicator, while the list scrolls and a moment longer.
@Composable
private fun ScrollIndicatorSlot(list: ScrollableState, indicator: @Composable () -> Unit) {
    val tabs = LocalTabsCrown.current
    if (tabs == null) {
        indicator()
        return
    }
    val isShown = LocalScreenIsActive.current
    val isScrolling = list.isScrollInProgress
    LaunchedEffect(isShown, isScrolling) {
        if (isShown && isScrolling) {
            tabs.showsScrolling = true
        } else if (isShown) {
            delay(SCROLL_INDICATOR_MILLIS)
            tabs.showsScrolling = false
        }
    }
    AnimatedVisibility(visible = isShown && tabs.showsScrolling, enter = fadeIn(), exit = fadeOut()) { indicator() }
}

private const val SCROLL_INDICATOR_MILLIS = 1000L

// The curved text and the edge button share the bottom edge, so the edge button wins.
@Composable
private fun Edges(edges: ScreenEdges, padding: PaddingValues, content: @Composable BoxScope.(PaddingValues) -> Unit) {
    Box(modifier = Modifier.fillMaxSize()) {
        // A List inside a ScrollView has a ScreenScaffold of its own, which mustn't show the edges a second time.
        CompositionLocalProvider(LocalScreenEdges provides ScreenEdges.None) {
            content(padding)
        }
        val curvedText = edges.curvedText
        if (curvedText != null && edges.toolbar.primary == null) {
            ScreenCurvedText(curvedText)
        } else if (curvedText != null) {
            LaunchedEffect(curvedText) {
                Log.w(LOG_TAG, "Wear.CurvedText and a Primary ToolbarItem share the bottom edge; the curved text isn't shown")
            }
        }
    }
}

@Composable
private fun ScreenEdges.timeTextSlot(): (@Composable () -> Unit)? {
    val node = timeText ?: return null
    // The AppScaffold draws it, which knows only the app's FlowDirection and not the page's.
    val direction = LocalLayoutDirection.current
    return remember(node, direction) {
        { CompositionLocalProvider(LocalLayoutDirection provides direction) { ScreenTimeText(node) } }
    }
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

// Along the bottom edge, where a text reads counterclockwise. It does so in a right-to-left layout too, which would only change the order of
// several texts.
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
