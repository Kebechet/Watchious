package com.kebechet.watchious.host

import androidx.compose.animation.core.Animatable
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.ClipOp
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.drawText

// Of a line of text's height, about as far as SwiftUI's digits go.
private const val DISTANCE = 0.5f

// The text of a Label with ContentTransition.NumericText, whose changed part rolls to the new one as SwiftUI's does: up to a larger number
// and down to a smaller one. Only what is drawn moves. The text itself is the new one at once, also for TalkBack.
internal class RollingDigits {
    var canMove = true

    private var last: TextLayoutResult? = null
    var roll by mutableStateOf<Roll?>(null)
        private set

    val onTextLayout: (TextLayoutResult) -> Unit = { layout ->
        val previous = last
        last = layout
        if (previous != null && previous.text != layout.text) {
            roll = if (canMove && previous.lineCount == 1 && layout.lineCount == 1) Roll(previous, layout) else null
        }
    }

    // In another size or font, too.
    fun current(): TextLayoutResult? = last

    fun end(ended: Roll) {
        if (roll === ended) {
            roll = null
        }
    }
}

internal class Roll(private val from: TextLayoutResult, to: TextLayoutResult) {
    val progress = Animatable(0f)
    private val prefix = from.text.commonPrefixWith(to.text).length
    private val suffix = from.text.drop(prefix).commonSuffixWith(to.text.drop(prefix)).length
    private val direction = if (number(to.text) < number(from.text)) -1 else 1

    fun draw(scope: DrawScope, to: TextLayoutResult, color: Color, drawText: () -> Unit) = with(scope) {
        val share = progress.value.coerceIn(0f, 1f)
        val distance = to.size.height * DISTANCE * direction
        val place = to.changed()
        if (place == null) {
            drawText()
        } else {
            clipRect(left = place.start, right = place.endInclusive, clipOp = ClipOp.Difference) { drawText() }
            drawPart(to, place, place.start, top = distance * (1 - share), color, alpha = share)
        }
        from.changed()?.let { drawPart(from, it, place?.start ?: it.start, top = -distance * share, color, alpha = 1 - share) }
    }

    private fun DrawScope.drawPart(layout: TextLayoutResult, part: ClosedFloatingPointRange<Float>, left: Float, top: Float, color: Color, alpha: Float) {
        val offset = Offset(left - part.start, top)
        clipRect(left = left, top = -size.height, right = left + part.endInclusive - part.start, bottom = size.height * 2) {
            drawText(layout, color, offset, alpha)
        }
    }

    private fun TextLayoutResult.changed(): ClosedFloatingPointRange<Float>? {
        val boxes = (prefix until text.length - suffix).map { getBoundingBox(it) }
        return if (boxes.isEmpty()) null else boxes.minOf { it.left }..boxes.maxOf { it.right }
    }
}

private val TextLayoutResult.text: String
    get() = layoutInput.text.text

// Its digits as one number, which is enough to tell which one of two times or prices is larger.
internal fun number(text: String): Double {
    // Also Arabic ones, whose minus comes after a mark that isn't shown.
    val digits = text.filter { it.isDigit() }.map { it.digitToInt() }.joinToString("").toDoubleOrNull() ?: 0.0
    val first = text.firstOrNull { !it.isWhitespace() && it.category != CharCategory.FORMAT }
    return if (first in listOf('-', '\u2212')) -digits else digits
}

// Null for a text that changes at once.
@Composable
internal fun rememberRollingDigits(node: UiNode): RollingDigits? {
    val transition = node.attribute("ContentTransition") ?: return null
    if (transition != "NumericText") {
        if (transition != "Identity") {
            reportUnknownValue(transition, "ContentTransition", node.type)
        }
        return null
    }

    val digits = remember { RollingDigits() }
    val canMove = canMove()
    digits.canMove = canMove
    val animation = node.animation() ?: DEFAULT_ANIMATION
    val roll = digits.roll
    if (roll != null) {
        LaunchedEffect(roll, canMove) {
            if (canMove) {
                roll.progress.animateTo(1f, animation)
            }
            digits.end(roll)
        }
    }
    return digits
}

internal fun Modifier.rolling(digits: RollingDigits, color: Color): Modifier = drawWithContent {
    val roll = digits.roll
    val layout = digits.current()
    if (roll == null || layout == null) drawContent() else roll.draw(this, layout, color) { drawContent() }
}
