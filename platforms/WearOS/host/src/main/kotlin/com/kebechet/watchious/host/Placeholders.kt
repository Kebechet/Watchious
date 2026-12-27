package com.kebechet.watchious.host

import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.RoundRect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Outline
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.drawOutline
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.placeholderShimmer
import androidx.wear.compose.material3.rememberPlaceholderState

// A control with IsPlaceholder, which stands for what the page still loads: blocks in place of its texts, icons and pictures, which
// Material's light runs over. A button or a card keeps its own shape.

// Whether the control or one around it is a placeholder.
internal val LocalIsPlaceholder = compositionLocalOf { false }

internal fun UiNode.isPlaceholder(): Boolean = attribute("IsPlaceholder") == "true"

// Of the color that the text or icon has, so that it can be seen on any button.
private const val BLOCK_ALPHA = 0.2f

// These draw themselves, so one block stands for all that is in them.
private val WHOLE_BLOCKS = setOf("Gauge", "ProgressView", "Slider", "Stepper", "Picker", "NativeView", "Shape", "GraphicsView", "Chart")

internal val PICTURE_BLOCK = RoundedCornerShape(6.dp)

// Round for a ring.
private object WholeBlock : Shape {
    private val rounded = RoundedCornerShape(12.dp)

    override fun createOutline(size: Size, layoutDirection: LayoutDirection, density: Density): Outline =
        (if (size.width == size.height) CircleShape else rounded).createOutline(size, layoutDirection, density)
}

@Composable
internal fun Modifier.wholePlaceholder(node: UiNode): Modifier =
    if (node.type in WHOLE_BLOCKS && !node.isPickerRow()) placeholderBlock(WholeBlock, LocalContentColor.current) else this

// Draws a block of that shape instead of what follows, in a placeholder.
@Composable
internal fun Modifier.placeholderBlock(shape: Shape, color: Color): Modifier {
    if (!LocalIsPlaceholder.current) {
        return this
    }
    val light = if (LocalIsAmbient.current) Modifier else Modifier.placeholderShimmer(rememberPlaceholderState(isVisible = true), shape, color)
    return then(light).drawWithContent {
        drawOutline(shape.createOutline(size, layoutDirection, this), color, alpha = BLOCK_ALPHA)
    }
}

// A block for each line of a text, about as high as its letters.
internal class LineBlocks : Shape {
    private var text by mutableStateOf<TextLayoutResult?>(null)

    val onTextLayout: (TextLayoutResult) -> Unit = { text = it }

    override fun createOutline(size: Size, layoutDirection: LayoutDirection, density: Density): Outline {
        val blocks = Path()
        val layout = text ?: return Outline.Generic(blocks)
        for (line in 0 until layout.lineCount) {
            val height = layout.getLineBottom(line) - layout.getLineTop(line)
            val margin = height * (1 - LINE_PART) / 2
            val left = layout.getLineLeft(line).coerceAtLeast(0f)
            val right = layout.getLineRight(line).coerceAtMost(size.width)
            if (right > left) {
                val radius = CornerRadius(height * LINE_PART / 3)
                blocks.addRoundRect(RoundRect(left, layout.getLineTop(line) + margin, right, layout.getLineBottom(line) - margin, radius))
            }
        }
        return Outline.Generic(blocks)
    }
}

private const val LINE_PART = 0.7f
