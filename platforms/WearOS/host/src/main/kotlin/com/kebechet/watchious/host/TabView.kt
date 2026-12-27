package com.kebechet.watchious.host

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.rotary.onPreRotaryScrollEvent
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalViewConfiguration
import androidx.compose.ui.platform.ViewConfiguration
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.wear.compose.foundation.LocalScreenIsActive
import androidx.wear.compose.foundation.pager.HorizontalPager
import androidx.wear.compose.foundation.pager.PagerState
import androidx.wear.compose.foundation.pager.VerticalPager
import androidx.wear.compose.foundation.pager.rememberPagerState
import androidx.wear.compose.foundation.rotary.RotaryScrollableDefaults
import androidx.wear.compose.foundation.rotary.rotaryScrollable
import androidx.wear.compose.material3.AnimatedPage
import androidx.wear.compose.material3.HorizontalPagerScaffold
import androidx.wear.compose.material3.PagerScaffoldDefaults
import androidx.wear.compose.material3.VerticalPageIndicator
import androidx.wear.compose.material3.VerticalPagerScaffold
import kotlinx.coroutines.launch

// Each tab has all that a page has: its background, ScreenScaffold, edges and what the crown turns.
@Composable
internal fun WatchTabView(node: UiNode, dispatch: EventDispatch) {
    val tabs = node.children.filter { it.type == "Tab" }
    if (tabs.isEmpty()) {
        return
    }

    val selectedIndex = node.attribute("SelectedIndex")?.toIntOrNull() ?: 0
    val state = rememberPagerState(initialPage = selectedIndex.coerceIn(tabs.indices)) { tabs.size }
    FollowSelectedIndex(node, selectedIndex, tabs.size, state, dispatch)

    val pageEdges = LocalScreenEdges.current
    val isRound = LocalConfiguration.current.isScreenRound
    val takenSwipes = LocalTakenSwipes.current + if (node.attribute("Style") == "HorizontalPage") setOf("Left", "Right") else setOf("Up", "Down")
    val showTab: @Composable (Int) -> Unit = { index ->
        tabs.getOrNull(index)?.let { tab ->
            key(tab.id) {
                val content = @Composable {
                    CompositionLocalProvider(LocalTakenSwipes provides takenSwipes) {
                        ScreenContent(tab, tab.screenEdges().within(pageEdges), dispatch)
                    }
                }
                // It cuts a circle out of the tab.
                if (isRound) AnimatedPage(index, state, content = content) else content()
            }
        }
    }
    when (val style = node.attribute("Style")) {
        "HorizontalPage" -> HorizontalTabs(state, showTab)
        else -> {
            if (style != null && style != "VerticalPage") {
                reportUnknownValue(style, "Style", node.type)
            }
            VerticalTabs(state, hasList = { index -> tabs.getOrNull(index)?.scrolls() == true }, showTab)
        }
    }
}

// On the first tab a swipe from the left edge goes back to the page below, which the HorizontalPager leaves to the NavigationStack.
@Composable
private fun HorizontalTabs(state: PagerState, showTab: @Composable (Int) -> Unit) {
    val touch = LocalViewConfiguration.current
    val pagerTouch = remember(touch) { EarlyTouch(touch, share = 0.8f) }
    HorizontalPagerScaffold(state) {
        CompositionLocalProvider(LocalViewConfiguration provides pagerTouch) {
            HorizontalPager(
                state = state,
                flingBehavior = PagerScaffoldDefaults.snapWithSpringFlingBehavior(state),
                userScrollEnabled = LocalIsEnabled.current,
            ) { index ->
                CompositionLocalProvider(LocalViewConfiguration provides touch) { showTab(index) }
            }
        }
    }
}

// Wear's HorizontalPager waits for a finger to move 10 % further than the NavigationStack's BasicSwipeToDismissBox around it does. Of a
// slow swipe that one would see enough first and take it, also one to the left, which it has no use for.
internal class EarlyTouch(touch: ViewConfiguration, share: Float) : ViewConfiguration by touch {
    override val touchSlop: Float = touch.touchSlop * share
}

@Composable
private fun VerticalTabs(state: PagerState, hasList: (Int) -> Boolean, showTab: @Composable (Int) -> Unit) {
    val isEnabled = LocalIsEnabled.current
    // Of a bezel that clicks, each step is a tab. Of a crown, Wear's crown handling takes at most a tab's height for one.
    val hasSteps = LocalContext.current.packageManager.hasSystemFeature("android.hardware.rotaryencoder.lowres")
    // Its default sensitivity is meant for many pages: a short turn would skip one.
    val behavior = RotaryScrollableDefaults.snapBehavior(state, snapSensitivity = RotaryScrollableDefaults.LowSnapSensitivity)
    val hasListNow by rememberUpdatedState(hasList)
    val scope = rememberCoroutineScope()
    val tabsCrown = remember(state, hasSteps, behavior) {
        TabsCrown(
            tabDistance = { if (hasSteps) 1f else state.layoutInfo.pageSize.toFloat() },
            hasList = { step -> hasListNow(state.currentPage + step) },
            turn = { event ->
                // Of a crown it is too little to be missed, and Wear's crown handling can't take the next one while it has this one.
                if (hasSteps) {
                    scope.launch {
                        with(behavior) {
                            performScroll(event.uptimeMillis, event.verticalScrollPixels, event.inputDeviceId, Orientation.Vertical)
                        }
                    }
                }
            },
        )
    }
    VerticalPagerScaffold(
        pagerState = state,
        modifier = Modifier.onPreRotaryScrollEvent { event -> !isEnabled || tabsCrown.onTurn(event) },
        // The list's scroll indicator has the same place.
        pageIndicator = {
            AnimatedVisibility(visible = !tabsCrown.showsScrolling, enter = fadeIn(), exit = fadeOut()) { VerticalPageIndicator(state) }
        },
    ) {
        // Behind the tabs and not around them: Wear's crown handling takes a turn before the focused control in it gets it.
        Box(Modifier.fillMaxSize().clearAndSetSemantics {}.rotaryScrollable(behavior, tabsCrown.focusRequester))
        VerticalPager(
            state = state,
            flingBehavior = PagerScaffoldDefaults.snapWithSpringFlingBehavior(state),
            userScrollEnabled = isEnabled,
            rotaryScrollableBehavior = null,
        ) { index ->
            // What a tab without a list has: a control in it that was touched last, or else the tabs.
            val crown = remember(tabsCrown) { ScreenCrown(tabsCrown.focusRequester) }
            if (LocalScreenIsActive.current) {
                SideEffect { tabsCrown.shownTab = crown }
            }
            CompositionLocalProvider(LocalTabsCrown provides tabsCrown, LocalScreenCrown provides crown) {
                Box(Modifier.fillMaxSize().tabCrown(tabsCrown, crown)) { showTab(index) }
            }
        }
    }
}

// The user turns the tabs without waiting for C#, which hears of a tab once it has settled. Only a change of the SelectedIndex turns them
// from C#, also one while another page was on top of this one.
@Composable
private fun FollowSelectedIndex(node: UiNode, selectedIndex: Int, tabCount: Int, state: PagerState, dispatch: EventDispatch) {
    var knownIndex by rememberSaveable { mutableIntStateOf(selectedIndex) }
    LaunchedEffect(selectedIndex) {
        if (selectedIndex != knownIndex) {
            knownIndex = selectedIndex
            state.animateScrollToPage(selectedIndex.coerceIn(0, tabCount - 1))
        }
    }
    LaunchedEffect(state) {
        var hasTurned = false
        snapshotFlow { state.isScrollInProgress to state.currentPage }
            .collect { (isTurning, index) ->
                if (isTurning) {
                    hasTurned = true
                } else if (hasTurned) {
                    hasTurned = false
                    if (index != knownIndex.coerceIn(0, state.pageCount - 1)) {
                        knownIndex = index
                        node.dispatch("selected", index.toString(), dispatch)
                    }
                }
            }
    }
}
