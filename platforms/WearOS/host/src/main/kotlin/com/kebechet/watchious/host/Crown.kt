package com.kebechet.watchious.host

import androidx.compose.foundation.focusable
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.ScrollableState
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.nestedscroll.NestedScrollConnection
import androidx.compose.ui.input.nestedscroll.NestedScrollSource
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.rotary.RotaryScrollEvent
import androidx.compose.ui.input.rotary.onRotaryScrollEvent
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.unit.Velocity
import androidx.wear.compose.foundation.LocalScreenIsActive
import androidx.wear.compose.foundation.rotary.RotaryScrollableBehavior
import androidx.wear.compose.foundation.rotary.rotaryScrollable
import kotlin.math.abs
import kotlin.math.sign

// What the crown (or the rotating bezel) turns on a screen: its scrolling list, or the control on it that was touched
// last (a Picker or a DigitalCrownRotation), as in Wear OS's own apps. Wear's crown handling takes a turn on its way
// down to the focused control (RotaryInputNode.onPreRotaryScrollEvent), so a list that kept its handling would take
// every turn from a control inside it: the list drops it while a control has the crown.
// controlIsFirst: the crown turns a control that wants it from the start, and scrolls only after a touch beside it. So it is on a page that scrolls
// just because it is too high, as on one that isn't, where nothing else wants the crown.
internal class ScreenCrown(val focusRequester: FocusRequester = FocusRequester(), val controlIsFirst: Boolean = false) {
    var control by mutableStateOf<Any?>(null)
}

// Null outside a scrolling list and tabs above each other.
internal val LocalScreenCrown = staticCompositionLocalOf<ScreenCrown?> { null }

@Composable
internal fun rememberControlsCrown(): ScreenCrown = LocalScreenCrown.current ?: remember { ScreenCrown(controlIsFirst = true) }

@Composable
internal fun rememberScreenCrown(list: ScrollableState, controlIsFirst: Boolean = false): ScreenCrown {
    val crown = remember { ScreenCrown(controlIsFirst = controlIsFirst) }
    TakeCrown(crown)
    val tabs = LocalTabsCrown.current
    val isShown = LocalScreenIsActive.current
    DisposableEffect(tabs, isShown) {
        if (isShown) {
            tabs?.show(crown, list)
        }
        onDispose { tabs?.hide(crown) }
    }
    return crown
}

// Unless a control has the crown, and only on the page and tab that are shown. Again when hasMoved changes: adding or removing the
// edge button moves a list into the other ScreenScaffold, and its focus doesn't come along.
@Composable
internal fun TakeCrown(crown: ScreenCrown, hasMoved: Boolean = false) {
    val isShown = LocalScreenIsActive.current
    LaunchedEffect(crown.control, isShown, hasMoved) {
        if (crown.control == null && isShown) {
            crown.focusRequester.requestFocus()
        }
    }
}

internal val LocalTabsCrown = staticCompositionLocalOf<TabsCrown?> { null }

// Tabs above each other turn with the crown, and so does a list in one of them. The list has it first, and once it is at its end, the
// next turn in that direction gives it to the tabs, as on watchOS.
// tabDistance is how far the crown turns for the next tab, hasList tells about the one before (-1) or after (1) the shown one, and turn
// gives the tabs an event that came before they had the crown.
internal class TabsCrown(
    private val tabDistance: () -> Float,
    private val hasList: (Int) -> Boolean,
    private val turn: (RotaryScrollEvent) -> Unit,
) {
    val focusRequester = FocusRequester()

    // What the shown tab has besides a list.
    var shownTab: ScreenCrown? = null
    private var shownList: Pair<ScreenCrown, ScrollableState>? = null
    private var isPastList = false
    private var isStillTurning = false
    private var isScrolledByCrown = false
    private var lastTurn = 0L
    private var turnedTabs = 0f

    // Whether the shown tab's list shows how far it is scrolled.
    var showsScrolling by mutableStateOf(false)

    fun show(crown: ScreenCrown, list: ScrollableState) {
        shownList = crown to list
        isPastList = false
        isStillTurning = true
    }

    fun hide(crown: ScreenCrown) {
        if (shownList?.first === crown) {
            shownList = null
            showsScrolling = false
        }
    }

    // A list hands what is left of a scroll at its end to the pager around it. That is right for a finger, but one long turn of the crown
    // would show the end of the list only for a moment.
    val listScroll = object : NestedScrollConnection {
        override fun onPostScroll(consumed: Offset, available: Offset, source: NestedScrollSource): Offset =
            if (isScrolledByCrown) available else Offset.Zero

        override suspend fun onPostFling(consumed: Velocity, available: Velocity): Velocity =
            if (isScrolledByCrown) available else Velocity.Zero
    }

    fun onTouch() {
        isScrolledByCrown = false
    }

    // Before what has the crown sees the turn. True keeps it from that: from the next one on another one has the crown.
    fun onTurn(event: RotaryScrollEvent): Boolean {
        val rest = event.uptimeMillis - lastTurn
        val isNewTurn = rest > REST_MILLIS
        lastTurn = event.uptimeMillis
        // What is left of the turn that brought the tab doesn't scroll its list.
        isStillTurning = isStillTurning && !isNewTurn
        isScrolledByCrown = true
        if (rest > SNAP_MILLIS) {
            turnedTabs = 0f
        }
        if (shownTab?.control != null || shownList?.first?.control != null) {
            return false
        }
        if (isStillTurning) {
            return true
        }
        val (crown, list) = shownList ?: return turnTabs(event)
        val canScroll = if (event.verticalScrollPixels > 0) list.canScrollForward else list.canScrollBackward
        if (canScroll == !isPastList || (!canScroll && !isNewTurn)) {
            return isPastList && turnTabs(event)
        }
        isPastList = !canScroll
        if (isPastList) {
            focusRequester.requestFocus()
            turnTabs(event)
            turn(event)
        } else {
            crown.focusRequester.requestFocus()
        }
        return true
    }

    // A quick turn goes on before the next tab is there to take the crown. It would pass a list that way, so it ends with the tab of one.
    private fun turnTabs(event: RotaryScrollEvent): Boolean {
        turnedTabs += event.verticalScrollPixels
        isStillTurning = abs(turnedTabs) > tabDistance() && hasList(turnedTabs.sign.toInt())
        return false
    }
}

// A crown that rests this long starts a new turn, as in Wear's crown handling.
private const val REST_MILLIS = 200L

// After this rest Wear's crown handling lets a tab that was turned only a bit go back to its place.
private const val SNAP_MILLIS = 100L

// The screen's list turns with the crown unless a control has it. A touch anywhere on the list takes the crown back;
// it is seen in the Initial pass, which goes from the outside in, before a touched control sees it and takes the crown for itself.
internal fun Modifier.screenCrown(crown: ScreenCrown, behavior: RotaryScrollableBehavior): Modifier =
    then(if (crown.control == null) Modifier.rotaryScrollable(behavior, crown.focusRequester) else Modifier).takeCrownBackOnTouch(crown)

private fun Modifier.takeCrownBackOnTouch(crown: ScreenCrown, onTouch: () -> Unit = {}): Modifier =
    pointerInput(crown) {
        awaitEachGesture {
            awaitFirstDown(requireUnconsumed = false, pass = PointerEventPass.Initial)
            crown.control = null
            onTouch()
        }
    }

// Around a tab, with the crown of what it has besides a list.
internal fun Modifier.tabCrown(tabs: TabsCrown, crown: ScreenCrown): Modifier =
    takeCrownBackOnTouch(crown, tabs::onTouch).nestedScroll(tabs.listScroll)

@Composable
internal fun Modifier.pickerCrown(node: UiNode, behavior: RotaryScrollableBehavior, dispatch: EventDispatch, onTaken: () -> Unit): Modifier {
    val crown = rememberControlsCrown()
    val focusRequester = rememberControlFocus(node, crown, dispatch, onTaken)
    return rotaryScrollable(behavior, focusRequester)
        .takeCrownOnTouch(crown, focusRequester)
}

@Composable
internal fun Modifier.controlCrown(node: UiNode, dispatch: EventDispatch, onTurn: (RotaryScrollEvent) -> Unit): Modifier {
    val crown = rememberControlsCrown()
    val focusRequester = rememberControlFocus(node, crown, dispatch)
    return onRotaryScrollEvent { event ->
        onTurn(event)
        true
    }
        .focusRequester(focusRequester)
        .focusable()
        .takeCrownOnTouch(crown, focusRequester)
}

// The focus of a control that the crown turns (FocusableView.cs): the user gives it the crown with a touch, and C# with IsFocused. On a screen
// without a scrolling list or tabs above each other nothing else wants the crown, so the first one has it from the start. The screen's list
// gets the crown back when the control leaves the screen.
@Composable
private fun rememberControlFocus(node: UiNode, crown: ScreenCrown, dispatch: EventDispatch, onTaken: () -> Unit = {}): FocusRequester {
    val focusRequester = remember { FocusRequester() }
    val focusManager = LocalFocusManager.current
    val isShown = LocalScreenIsActive.current
    val isWanted = node.attribute("IsFocused") == "true"
    // What C# knows, from its own attribute or from the last event. An answer to an event doesn't move the crown.
    var known by remember { mutableStateOf(false) }
    LaunchedEffect(crown, isShown) {
        if (crown.controlIsFirst && isShown && crown.control == null) {
            crown.control = focusRequester
        }
    }
    LaunchedEffect(crown, isWanted, isShown) {
        if (!isShown || isWanted == known) {
            return@LaunchedEffect
        }
        known = isWanted
        if (isWanted) {
            crown.control = focusRequester
        } else if (crown.control === focusRequester) {
            focusManager.clearFocus()
            crown.control = null
        }
    }
    LaunchedEffect(crown.control, isShown) {
        if (!isShown) {
            return@LaunchedEffect
        }
        val hasCrown = crown.control === focusRequester
        if (hasCrown) {
            focusRequester.requestFocus()
            onTaken()
        }
        if (hasCrown != known) {
            known = hasCrown
            node.dispatch("focuschanged", hasCrown.toString(), dispatch)
        }
    }
    DisposableEffect(crown) {
        onDispose {
            if (crown.control === focusRequester) {
                crown.control = null
            }
        }
    }
    return focusRequester
}

private fun Modifier.takeCrownOnTouch(crown: ScreenCrown, focusRequester: FocusRequester): Modifier =
    pointerInput(crown) {
        awaitEachGesture {
            // After the list above took it (screenCrown), and only a touch that an InputTransparent control lets through.
            awaitFirstDown(pass = PointerEventPass.Initial)
            crown.control = focusRequester
            focusRequester.requestFocus()
        }
    }
