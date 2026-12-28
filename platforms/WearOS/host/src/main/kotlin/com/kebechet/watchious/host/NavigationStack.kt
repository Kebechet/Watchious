package com.kebechet.watchious.host

import android.os.Build
import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.gestures.draggable
import androidx.compose.foundation.gestures.rememberDraggableState
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.systemGestureExclusion
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.movableContentOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.ScrollAxisRange
import androidx.compose.ui.semantics.horizontalScrollAxisRange
import androidx.compose.ui.semantics.semantics
import androidx.wear.compose.foundation.BasicSwipeToDismissBox
import androidx.wear.compose.foundation.SwipeToDismissValue
import androidx.wear.compose.foundation.rememberSwipeToDismissBoxState
import androidx.wear.compose.material3.ScreenScaffold

private const val NO_PAGE = -1

// The pages of a Watchious NavigationStack element: the top page is shown, and swiping it away reveals the page
// below, as in Wear OS navigation. The back button goes through BackNavigation. Either way the host reports how
// many pages are left, and C# removes the rest. A page that decides itself (IPage.HandlesBack in C#) stays, and C# closes it.
@Composable
internal fun NavigationStack(node: UiNode, dispatch: EventDispatch) {
    val pages = node.children.filter { it.type == "Page" }
    val top = pages.lastOrNull() ?: return
    val previous = pages.getOrNull(pages.size - 2)

    // Keeps each page's saveable state (such as its scroll position) while another page is on top of it.
    val pageStates = rememberSaveableStateHolder()
    val shownPageIds = remember { mutableSetOf<Int>() }
    val pageIds = pages.map { it.id }.toSet()
    LaunchedEffect(pageIds) {
        (shownPageIds - pageIds).forEach(pageStates::removeState)
        shownPageIds.retainAll(pageIds)
        shownPageIds.addAll(pageIds)
    }

    val isBackEnabled = top.attribute("IsBackEnabled") != "false"
    val asksPage by rememberUpdatedState(top.events.containsKey("backpressed"))
    val askPage by rememberUpdatedState { top.dispatch("backpressed", null, dispatch) }
    val goBack by rememberUpdatedState { node.dispatch("back", (pages.size - 1).toString(), dispatch) }
    val pressBack by rememberUpdatedState {
        when {
            !isBackEnabled -> {}
            asksPage -> askPage()
            else -> goBack()
        }
    }
    val backNavigation = LocalBackNavigation.current
    val canGoBack = previous != null
    // On the root page, Wear OS would leave the app.
    val takesBack = canGoBack || !isBackEnabled
    DisposableEffect(backNavigation, takesBack) {
        if (takesBack) {
            backNavigation?.enable { pressBack() }
        }
        onDispose { backNavigation?.disable() }
    }

    // The page follows the finger, and slides back when it decides itself.
    val swipe = rememberSwipeToDismissBoxState(
        confirmStateChange = remember {
            { value ->
                val isAsked = value == SwipeToDismissValue.Dismissed && asksPage
                if (isAsked) {
                    askPage()
                }
                !isAsked
            }
        },
    )
    BasicSwipeToDismissBox(
        onDismissed = { goBack() },
        modifier = if (isBackEnabled) Modifier else Modifier.withoutSwipeBack(),
        state = swipe,
        backgroundKey = previous?.id ?: NO_PAGE,
        contentKey = top.id,
        userSwipeEnabled = canGoBack && isBackEnabled,
    ) { isBackground ->
        val page = if (isBackground) previous else top
        if (page != null) {
            key(page.id) {
                pageStates.SaveableStateProvider(page.id) {
                    // Wear OS goes back, or closes the app on its first page, on a swipe to the right, in every language.
                    val takenSwipes = if (page.attribute("IsBackEnabled") == "false") emptySet() else setOf("Right")
                    CompositionLocalProvider(LocalTakenSwipes provides takenSwipes) {
                        WithFlowDirection(page) { ScreenContent(page, page.screenEdges(), dispatch) }
                    }
                }
            }
        }
    }
    OpenDialog(node, dispatch)
}

// Takes the swipes that would go back, and does nothing with them. Otherwise a button under the finger would be pressed. And Wear OS
// closes the app on a swipe to the right where nothing scrolls that way: as Wear's own swipeableV2, this says that something does.
@Composable
private fun Modifier.withoutSwipeBack(): Modifier {
    val modifier = if (Build.VERSION.SDK_INT > Build.VERSION_CODES.TIRAMISU) systemGestureExclusion() else this
    return modifier
        .semantics { horizontalScrollAxisRange = ScrollAxisRange(value = { 1f }, maxValue = { 1f }) }
        .draggable(rememberDraggableState { }, Orientation.Horizontal)
}

// The page's toolbar items are over it.
@Composable
private fun FullScreenView(node: UiNode, toolbar: Toolbar, dispatch: EventDispatch) {
    // The edge button brings another ScreenScaffold when it comes or goes, in which the view would start again.
    val view = remember(node, dispatch) { movableContentOf { RenderNode(node, dispatch, LayoutParent.SCREEN) } }
    EdgesPage(dispatch, view) {
        RoundScreen {
            Column(Modifier.fillMaxSize().padding(pagePadding(toolbar))) {
                ColumnToolbarRow(toolbar.topRow, TOP_ROW_PADDING, dispatch)
                Spacer(Modifier.weight(1f))
                ColumnToolbarRow(toolbar.bottomRow, BOTTOM_ROW_PADDING, dispatch)
            }
        }
    }
}

// What a page shows, or a tab of its TabView.
@Composable
internal fun ScreenContent(page: UiNode, edges: ScreenEdges, dispatch: EventDispatch) {
    val children = rememberPageChildren(page)
    CompositionLocalProvider(LocalScreenEdges provides edges) {
        PageBackground(page) {
            WithScreenLevel {
                if (page.hasScreenScaffold()) {
                    PerformScrollRequests(page, dispatch)
                    children.forEach { child ->
                        key(child.node.id) { FillingNode(child.node, dispatch, child.modifier()) }
                    }
                } else {
                    LocalScreenCrown.current?.let { TakeCrown(it) }
                    val crown = rememberControlsCrown()
                    val stepper = page.onlyStepper(edges)
                    val fullScreenView = page.fullScreenView()
                    val pageHeight = rememberPageHeight(page)
                    if (fullScreenView != null) {
                        PerformScrollRequests(page, dispatch)
                        CompositionLocalProvider(LocalScreenCrown provides crown) { FullScreenView(fullScreenView, edges.toolbar, dispatch) }
                    } else if (stepper != null) {
                        // Material's stepper has its button where the time is, but not on the dimmed screen.
                        PerformScrollRequests(page, dispatch)
                        ScreenScaffold(timeText = if (LocalIsAmbient.current) null else ({})) {
                            CompositionLocalProvider(LocalScreenCrown provides crown) {
                                key(stepper.id) { RenderNode(stepper, dispatch, LayoutParent.SCREEN) }
                            }
                        }
                    } else {
                        CompositionLocalProvider(LocalPageHeight provides pageHeight) {
                            if (pageHeight.isTooSmall) {
                                WatchScrollView(page, dispatch, pageHeight)
                            } else {
                                PerformScrollRequests(page, dispatch)
                                CompositionLocalProvider(LocalScreenCrown provides crown) {
                                    RoundScreen {
                                        if (!edges.isEmpty) {
                                            EdgesPage(dispatch) { PageContent(page, edges.toolbar, pageHeight, dispatch) }
                                        } else {
                                            PageContent(page, edges.toolbar, pageHeight, dispatch)
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
