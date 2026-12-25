package com.kebechet.watchious.host

import androidx.compose.animation.core.Animatable
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.offset
import kotlin.math.roundToInt

// How a control comes and goes (View.Transition in C#), while the ones beside it make room. C# has removed it at once, so its container
// keeps showing it until it has left.

// A child of a container, or a row of a Grid with all of its cells. Its share of its own place in there goes from 0, when it isn't there, to 1.
internal class ShownChild(val node: UiNode, isNew: Boolean, private val onLeft: (ShownChild) -> Unit) {
    private var progress by mutableStateOf(if (isNew) Animatable(0f) else null)
    private var leavesToEnd = false

    var isLeaving by mutableStateOf(false)
        private set

    val share: Float
        get() = progress?.value?.coerceAtLeast(0f) ?: 1f

    val isMoving: Boolean
        get() = share != 0f && share != 1f

    fun leave() {
        leavesToEnd = leavesToEnd || share >= 1f
        progress = progress ?: Animatable(1f)
        isLeaving = true
    }

    fun comeBack() {
        isLeaving = false
    }

    @Composable
    fun modifier(): Modifier {
        Move()
        return modifier(node)
    }

    @Composable
    fun Move() {
        val progress = progress ?: return
        val animated = if (node.type == "GridRow") node.children.firstOrNull { it.hasTransition() } else node
        val animation = animated?.animation() ?: DEFAULT_ANIMATION
        val canMove = canMove()
        val area = LocalRoundArea.current
        LaunchedEffect(isLeaving, canMove) {
            area?.moving?.add(this@ShownChild)
            try {
                val share = if (isLeaving) 0f else 1f
                if (canMove) progress.animateTo(share, animation) else progress.snapTo(share)
            } finally {
                area?.moving?.remove(this@ShownChild)
            }
            if (isLeaving) {
                onLeft(this@ShownChild)
            }
        }
    }

    // How the control, or this one of the row's cells, looks on its way.
    @Composable
    fun modifier(node: UiNode): Modifier {
        if (progress == null) {
            return Modifier
        }

        val kinds = node.transitions()
        val isMirrored = LocalLayoutDirection.current == LayoutDirection.Rtl
        val look = Modifier.graphicsLayer {
            if ("Opacity" in kinds) {
                alpha = share.coerceAtMost(1f)
            }
            if ("Scale" in kinds) {
                scaleX = share
                scaleY = share
            }
            if ("Slide" in kinds) {
                val towardsEnd = if (leavesToEnd) 1 - share else share - 1
                translationX = size.width * (if (isMirrored) -towardsEnd else towardsEnd)
            }
        }
        // For a finger and TalkBack it is gone already.
        return if (isLeaving) look.inputTransparent().clearAndSetSemantics {} else look
    }
}

private class ShownChildren {
    private var children: List<ShownChild>? = null

    // Another one each time that a child has left.
    private var version by mutableIntStateOf(0)

    fun update(nodes: List<UiNode>, canMove: Boolean, keepsLeaving: Boolean = true): List<ShownChild> {
        version
        val last = children
        val lastByNode = last?.associateBy { it.node }.orEmpty()
        val lastIds = last?.map { it.node.id }.orEmpty().toSet()
        val next = nodes.map { node ->
            // After an error the whole tree is built again, from other nodes with the same ids.
            val isNew = last != null && canMove && node.id !in lastIds && node.hasTransition()
            lastByNode[node]?.also { it.comeBack() } ?: ShownChild(node, isNew, ::remove)
        }.toMutableList()

        val nextIds = nodes.map { it.id }.toSet()
        last?.filter { it.node.id !in nextIds }?.forEach { child ->
            if (!child.isLeaving) {
                if (!canMove || !keepsLeaving || !child.node.hasTransition()) {
                    return@forEach
                }
                child.leave()
            }
            // Behind the one that it was behind.
            val previous = last.take(last.indexOf(child)).lastOrNull { it in next }
            next.add(next.indexOf(previous) + 1, child)
        }
        children = next
        return next
    }

    private fun remove(child: ShownChild) {
        children = children?.minus(child)
        version++
    }
}

@Composable
internal fun rememberShownChildren(nodes: List<UiNode>): List<ShownChild> = remember { ShownChildren() }.update(nodes, canMove())

// Of a page. A List, ScrollView or TabView fills it, and comes with its Transition also when it replaces something else, such as a
// ProgressView. That is gone at once, as nothing is left of the column it was in.
@Composable
internal fun rememberPageChildren(page: UiNode): List<ShownChild> = remember { ShownChildren() }
    .update(page.children.filterNot { it.takesNoPlace() }, canMove() && page.hasScreenScaffold(), keepsLeaving = false)

// A row of a Grid comes and goes with its cells.
internal fun UiNode.hasTransition(): Boolean = attribute("Transition") != null || (type == "GridRow" && children.any { it.hasTransition() })

private fun UiNode.transitions(): List<String> = flags("Transition") { it == "Opacity" || it == "Scale" || it == "Slide" }

// Its place in a column of Compose's, with the gap above it.
internal fun Modifier.placeInColumn(child: ShownChild, gap: Density.() -> Int): Modifier = layout { measurable, constraints ->
    val top = gap()
    val placeable = measurable.measure(constraints.offset(vertical = -top))
    layout(placeable.width, top + (placeable.height * child.share).roundToInt()) { placeable.place(0, top) }
}

// The gap before each child of a stack. One that comes or goes brings its own, and the first one the gap behind it.
internal fun List<ShownChild>.gapsBefore(gap: Int): List<Int> {
    var largestShareBefore = 0f
    return map { child ->
        val share = child.share.coerceAtMost(1f)
        (gap * minOf(share, largestShareBefore)).roundToInt().also { largestShareBefore = maxOf(largestShareBefore, share) }
    }
}
