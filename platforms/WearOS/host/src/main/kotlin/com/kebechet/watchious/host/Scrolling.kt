package com.kebechet.watchious.host

import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.animate
import androidx.compose.animation.core.tween
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.gestures.ScrollScope
import androidx.compose.foundation.gestures.ScrollableState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.MutableState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.unit.LayoutDirection
import androidx.wear.compose.foundation.LocalReduceMotion
import androidx.wear.compose.foundation.lazy.TransformingLazyColumnState
import kotlin.math.abs
import kotlin.math.sign
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.withTimeoutOrNull

internal const val SCROLL_TO = "ScrollTo"
internal const val SCROLL_INTO_VIEW = "ScrollIntoView"

private const val SCROLL_MILLISECONDS = 500

// From further away the list jumps the first part of the way, as the rows in between would only flicker by.
private const val LONGEST_WAY_IN_SCREENS = 3f

// The rows change their height on the way, and the ones that weren't on the screen were only a guess.
private const val MOST_CORRECTIONS = 20

// For the content of a Virtualize's rows, which C# sends once they are on the screen, and for a control to have a place.
private const val CONTENT_MILLISECONDS = 1500L

private enum class ScrollPosition { MAKE_VISIBLE, START, CENTER, END }

// What C# wants a List, a ScrollView or a page to scroll to (ScrollRequests.cs), such as "3 true Row 12 Center" in the ScrollTo of node or "3 true
// Center" in its ScrollIntoView.
internal class ScrollRequest private constructor(val node: UiNode, private val attribute: String, value: String, private val answer: Answer) {
    constructor(node: UiNode, attribute: String, value: String) : this(node, attribute, value, Answer(node, attribute, value.substringBefore(' ')))

    private val parts = value.split(' ')
    val isAnimated = parts[1] == "true"
    val place = if (attribute == SCROLL_TO) parts[2] else null
    val number = parts.getOrNull(3)?.toIntOrNull()

    fun end(dispatch: EventDispatch) = answer.end(dispatch)

    // For what is around a horizontal ScrollView with the control, which has to be on the screen too.
    fun forRow(row: UiNode): ScrollRequest {
        answer.count++
        return ScrollRequest(row, attribute, "${parts[0]} ${parts[1]} MakeVisible", answer)
    }

    // How far an item has to move towards the top so that it is where C# wants it: the first one's place is at start, and the last one's at end.
    fun distance(top: Float, height: Float, start: Float, end: Float, viewport: Int): Float {
        val toStart = top - start
        val toEnd = top + height - end
        return when (position()) {
            ScrollPosition.START -> toStart
            // Where a round screen is widest.
            ScrollPosition.CENTER -> top + height / 2 - viewport / 2f
            ScrollPosition.END -> toEnd
            ScrollPosition.MAKE_VISIBLE -> when {
                toStart < 0 || height > end - start -> toStart
                else -> maxOf(toEnd, 0f)
            }
        }
    }

    // Once everything has scrolled that has to.
    private class Answer(private val node: UiNode, private val attribute: String, private val id: String) {
        var count = 1

        fun end(dispatch: EventDispatch) {
            count--
            if (count == 0) {
                node.dispatch(if (attribute == SCROLL_TO) "scrolledto" else "scrolledintoview", id, dispatch)
            }
        }
    }

    private fun position(): ScrollPosition = when (val name = if (place == "Start" || place == "End") place else parts.last()) {
        "MakeVisible" -> ScrollPosition.MAKE_VISIBLE
        "Start" -> ScrollPosition.START
        "Center" -> ScrollPosition.CENTER
        "End" -> ScrollPosition.END
        else -> {
            reportUnknownValue(name, attribute, node.type)
            ScrollPosition.MAKE_VISIBLE
        }
    }
}

// Tells C# that it is there, or that the user has taken over. Without scroll, nothing scrolls here, and it is there already.
@Composable
internal fun PerformScrollRequests(node: UiNode, dispatch: EventDispatch, scroll: suspend (ScrollRequest) -> Unit = {}) {
    val perform by rememberUpdatedState(scroll)
    val tell by rememberUpdatedState(dispatch)
    LaunchedEffect(node) {
        snapshotFlow { node.scrollRequests.lastOrNull() }.collectLatest { request ->
            if (request == null) {
                return@collectLatest
            }
            // Of several only the last one counts.
            node.scrollRequests.filter { it !== request }.forEach { it.end(node, tell) }
            try {
                perform(request)
            } catch (_: CancellationException) {
                currentCoroutineContext().ensureActive()
            }
            request.end(node, tell)
        }
    }
}

private fun ScrollRequest.end(container: UiNode, dispatch: EventDispatch) {
    // Not twice: a newer one may have ended it already.
    if (container.scrollRequests.remove(this)) {
        end(dispatch)
    }
}

internal fun UiNode.startsAtEnd(): Boolean = attribute("StartsAtEnd") == "true"

internal interface ContentScroll {
    // Within what the list is off by when it has put its last row at the end itself.
    val isAtEnd: Boolean

    // Of what is on the screen. TalkBack's jump to a row changes all of them, and content that grows leaves one of them where it is.
    val places: List<Any?>

    fun jumpToEnd()

    suspend fun perform(request: ScrollRequest, isAnimated: Boolean)
}

// Does what C# asks for. Returns whether a List or ScrollView with StartsAtEnd is at its end, and so stays there while content comes or grows. The
// user or the page scrolls it away.
@Composable
internal fun rememberFollowsEnd(node: UiNode, state: ScrollableState, scroll: ContentScroll, dispatch: EventDispatch): MutableState<Boolean> {
    val startsAtEnd = node.startsAtEnd()
    val followsEnd = rememberSaveable { mutableStateOf(startsAtEnd) }
    if (startsAtEnd) {
        LaunchedEffect(state) {
            var atEnd = emptyList<Any?>()
            snapshotFlow { Triple(state.isScrollInProgress, scroll.isAtEnd, scroll.places) }.collect { (isScrolling, isAtEnd, shown) ->
                if (isAtEnd) {
                    atEnd = shown
                }
                if (isScrolling) {
                    followsEnd.value = isAtEnd
                } else if (followsEnd.value && !isAtEnd) {
                    // A jump is over before this hears of a scroll.
                    val hasJumped = atEnd.isNotEmpty() && shown.zip(atEnd).none { (now, before) -> now == before }
                    if (hasJumped) followsEnd.value = false else scroll.jumpToEnd()
                }
            }
        }
    }
    val reducesMotion = LocalReduceMotion.current
    PerformScrollRequests(node, dispatch) { request ->
        followsEnd.value = false
        scroll.perform(request, request.isAnimated && !reducesMotion)
        followsEnd.value = startsAtEnd && scroll.isAtEnd
    }
    return followsEnd
}

// Moves a bit further in each frame, by what is left then: the way changes while rows get smaller, get their content or come and go. distance:
// null when the place is gone.
private suspend fun ScrollScope.scroll(isAnimated: Boolean, distance: () -> Float?) {
    if (isAnimated && (distance() ?: return) != 0f) {
        var done = 0f
        animate(0f, 1f, animationSpec = tween(SCROLL_MILLISECONDS, easing = FastOutSlowInEasing)) { value, _ ->
            if (value > done) {
                scrollBy((distance() ?: 0f) * (value - done) / (1 - done))
                done = value
            }
        }
    }
    repeat(MOST_CORRECTIONS) {
        val left = distance() ?: return
        if (abs(left) < 1 || scrollBy(left) == 0f) {
            return
        }
    }
}

internal class ListScroll(private val state: TransformingLazyColumnState, private val items: () -> List<ListItem>) : ContentScroll {
    // The space that a button needs above and below it on a round screen, so that none of it is cut off.
    var top = 0f
    var bottom = 0f

    override val isAtEnd: Boolean
        get() = with(state.layoutInfo) {
            val last = visibleItems.lastOrNull()
            last == null || (last.index == totalItemsCount - 1 && last.offset + last.transformedHeight + afterContentPadding <= viewportSize.height + END_TOLERANCE)
        }

    override val places: List<Any?>
        get() = with(state.layoutInfo) {
            val middle = visibleItems.firstOrNull { it.index == state.anchorItemIndex }?.key
            listOf(visibleItems.firstOrNull()?.let { it.key to it.offset }, middle to state.anchorItemScrollOffset)
        }

    override suspend fun perform(request: ScrollRequest, isAnimated: Boolean) {
        snapshotFlow { state.layoutInfo.viewportSize.height }.first { it > 0 }
        val index = indexOf(request) ?: return
        val viewport = state.layoutInfo.viewportSize.height
        val distance = distanceTo(request) ?: return
        if (abs(distance) > viewport * (if (isAnimated) LONGEST_WAY_IN_SCREENS else 1f)) {
            val rowsBefore = if (isAnimated) (viewport / averageHeight()).toInt() * distance.sign.toInt() else 0
            state.scrollToItem((index - rowsBefore).coerceIn(0, state.layoutInfo.totalItemsCount - 1))
        }
        state.scroll { scroll(isAnimated) { distanceTo(request) } }
        val hasContent = withTimeoutOrNull(CONTENT_MILLISECONDS) { snapshotFlow { state.isScrollInProgress || !hasMissingRows() }.first { it } }
        if (hasContent != null && !state.isScrollInProgress) {
            state.scroll { scroll(isAnimated = false) { distanceTo(request) } }
        }
    }

    // Once the list is measured again.
    override fun jumpToEnd() {
        val last = items().sumOf { it.count } - 1
        if (last >= 0) {
            state.requestScrollToItem(last, TO_END)
        }
    }

    // Of the row in the list, null for one that isn't there.
    private fun indexOf(request: ScrollRequest): Int? {
        val parts = items()
        val count = parts.sumOf { it.count }
        return when (request.place) {
            "Start" -> 0
            "End" -> count - 1
            // The title, the toolbar and the headers and footers aren't rows.
            "Row" -> {
                val rows = parts.indices.filter { parts[it].isRow() }.flatMap { part -> List(parts[part].count) { indexOf(parts, part, it) } }
                rows.getOrNull(request.number ?: 0) ?: rows.lastOrNull()
            }
            "Item" -> parts.indexOfFirst { it.node === request.node }.takeIf { it >= 0 }?.let { part ->
                parts[part].virtualRows?.indexOf(request.number ?: 0)?.let { indexOf(parts, part, it) }
            }
            else -> indexOfRowWith(request.node, parts)
        }?.takeIf { it in 0..<count }
    }

    private fun indexOfRowWith(node: UiNode, parts: List<ListItem>): Int? {
        val around = generateSequence(node) { it.parent }.toList()
        val part = parts.indexOfFirst { it.toolbarItems.isEmpty() && (it.swipeView ?: it.node) in around }
        if (part < 0) {
            return null
        }
        val rows = parts[part].virtualRows ?: return indexOf(parts, part, 0)
        val item = around.firstOrNull { it.type == "VirtualizeItem" }?.attribute("ItemId")?.toIntOrNull() ?: return null
        return rows.indexOf(item)?.let { indexOf(parts, part, it) }
    }

    private fun indexOf(parts: List<ListItem>, part: Int, row: Int): Int = parts.take(part).sumOf { it.count } + row

    private fun ListItem.isRow(): Boolean = toolbarItems.isEmpty() && !node.isSectionPart()

    private fun distanceTo(request: ScrollRequest): Float? {
        val index = indexOf(request) ?: return null
        val layout = state.layoutInfo
        val first = layout.visibleItems.firstOrNull() ?: return null
        val last = layout.visibleItems.last()
        val viewport = layout.viewportSize.height
        val start = maxOf(layout.beforeContentPadding.toFloat(), top)
        val end = viewport - maxOf(layout.afterContentPadding.toFloat(), bottom)
        val item = layout.visibleItems.firstOrNull { it.index == index }
        val rowHeight = averageHeight()
        val distance = when {
            item != null -> request.distance(item.offset.toFloat(), item.transformedHeight.toFloat(), start, end, viewport)
            index < first.index -> request.distance(first.offset - (first.index - index) * rowHeight, rowHeight, start, end, viewport)
            else -> request.distance(last.offset + last.transformedHeight + (index - last.index - 1) * rowHeight, rowHeight, start, end, viewport)
        }
        // No further than the list goes, or the way there would end too soon.
        val upTo = if (last.index == layout.totalItemsCount - 1) maxOf(last.offset + last.transformedHeight + layout.afterContentPadding - viewport, 0) else Int.MAX_VALUE
        val downTo = if (first.index == 0) minOf(first.offset - layout.beforeContentPadding, 0) else Int.MIN_VALUE
        return distance.coerceIn(downTo.toFloat(), upTo.toFloat())
    }

    private fun averageHeight(): Float = with(state.layoutInfo) {
        (visibleItems.last().run { offset + transformedHeight } - visibleItems.first().offset).toFloat() / visibleItems.size
    }.coerceAtLeast(1f)

    private fun hasMissingRows(): Boolean = state.layoutInfo.visibleItems.any { rowAt(it.index).type == "Virtualize" }

    // A Virtualize for one whose content isn't there.
    private fun rowAt(index: Int): UiNode {
        var left = index
        for (part in items()) {
            if (left < part.count) {
                return part.row(left).node
            }
            left -= part.count
        }
        error("The list has no row $index.")
    }

    private companion object {
        // Far above the middle of the screen, where the list puts an item by itself. It corrects that to the bottom.
        const val TO_END = 1_000_000
        const val END_TOLERANCE = 2
    }
}

// Of a ScrollView, or a page that scrolls. direction: of a horizontal one.
internal class ScrollViewScroll(private val state: ScrollState, private val direction: LayoutDirection? = null) : ContentScroll {
    // Of all that scrolls. A control's place on the screen follows only in the next frame, its place in this one stays as it is.
    var content: LayoutCoordinates? = null

    override val isAtEnd: Boolean get() = !state.canScrollForward

    override val places: List<Any?> get() = listOf(state.value)

    // The space before the first control and after the last one.
    var start = 0f
    var end = 0f

    override fun jumpToEnd() {
        state.dispatchRawDelta((state.maxValue - state.value).toFloat())
    }

    override suspend fun perform(request: ScrollRequest, isAnimated: Boolean) {
        snapshotFlow { state.maxValue }.first { it < Int.MAX_VALUE }
        when (request.place) {
            "Start" -> state.scroll { scroll(isAnimated) { -state.value.toFloat() } }
            "End" -> state.scroll { scroll(isAnimated) { (state.maxValue - state.value).toFloat() } }
            "Row" -> reportUnknownValue(request.place, SCROLL_TO, request.node.type)
            else -> performToControl(request, isAnimated)
        }
    }

    private suspend fun performToControl(request: ScrollRequest, isAnimated: Boolean) {
        val id = request.number?.toString()
        val target = if (request.place == "Item") request.node.children.firstOrNull { it.attribute("ItemId") == id } else request.node
        if (target == null) {
            return
        }
        target.isScrollTarget = true
        try {
            // Not for one with IsVisible="false", which has no place.
            withTimeoutOrNull(CONTENT_MILLISECONDS) { snapshotFlow { target.coordinates }.first { it != null } } ?: return
            state.scroll { scroll(isAnimated) { distanceTo(target, request) } }
        } finally {
            target.isScrollTarget = false
            target.coordinates = null
        }
    }

    private fun distanceTo(target: UiNode, request: ScrollRequest): Float? {
        val coordinates = target.coordinates?.takeIf { it.isAttached } ?: return null
        val all = content?.takeIf { it.isAttached } ?: return null
        val place = all.localBoundingBoxOf(coordinates, clipBounds = false)
        val before = when (direction) {
            null -> place.top
            LayoutDirection.Ltr -> place.left
            LayoutDirection.Rtl -> all.size.width - place.right
        }
        val viewport = state.viewportSize
        return request.distance(before - state.value, if (direction == null) place.height else place.width, start, viewport - end, viewport)
            .coerceIn(-state.value.toFloat(), (state.maxValue - state.value).toFloat())
    }
}

internal fun Modifier.scrollTarget(node: UiNode): Modifier = if (node.isScrollTarget) onGloballyPositioned { node.coordinates = it } else this
