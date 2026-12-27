package com.kebechet.watchious.host

import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.foundation.text.modifiers.TextAutoSizeLayoutScope
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.takeOrElse
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.isSpecified
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.LocalTextConfiguration
import androidx.wear.compose.material3.LocalTextStyle
import java.text.BreakIterator

// Material's Text breaks a word that is wider than the control into two, and cuts off what doesn't fit into its lines, as happens on a small
// watch with the largest text of its settings. This one gets smaller there. canBeCut: only for a word, as the app chose how many lines
// there are.
@Composable
internal fun WatchText(
    text: String,
    modifier: Modifier = Modifier,
    color: Color = Color.Unspecified,
    style: TextStyle = LocalTextStyle.current,
    textAlign: TextAlign? = LocalTextConfiguration.current.textAlign,
    overflow: TextOverflow = LocalTextConfiguration.current.overflow,
    maxLines: Int = LocalTextConfiguration.current.maxLines,
    canBeCut: Boolean = false,
    onTextLayout: ((TextLayoutResult) -> Unit)? = null,
) {
    val textColor = color.takeOrElse { style.color.takeOrElse { LocalContentColor.current } }
    val blocks = if (LocalIsPlaceholder.current) remember { LineBlocks() } else null
    val size = style.fontSize
    // Its lines and letters get closer with it.
    fun TextUnit.relative(): TextUnit = if (isSp && size.isSp) (value / size.value).em else this
    BasicText(
        text = text,
        modifier = if (blocks == null) modifier else modifier.placeholderBlock(blocks, textColor),
        style = style.copy(lineHeight = style.lineHeight.relative(), letterSpacing = style.letterSpacing.relative(), textAlign = textAlign ?: style.textAlign),
        onTextLayout = if (blocks == null) onTextLayout else blocks.onTextLayout,
        overflow = overflow,
        maxLines = maxLines,
        color = { textColor },
        autoSize = remember(size, canBeCut) { if (size.isSpecified) FittingSize(size, canBeCut) else null },
    )
}

// 12 sp at the normal text size, the least that Google asks for (WO-V14).
private val SMALLEST_SIZE = 12.dp

private data class FittingSize(private val size: TextUnit, private val canBeCut: Boolean) : TextAutoSize {
    override fun TextAutoSizeLayoutScope.getFontSize(constraints: Constraints, text: AnnotatedString): TextUnit {
        fun fits(size: TextUnit): Boolean = performLayout(constraints, text, size).let { it.hasWholeWords() && (canBeCut || !it.isCut()) }

        if (fits(size)) {
            return size
        }
        var tooLarge = size.toPx().toInt()
        var fitting = SMALLEST_SIZE.roundToPx()
        // A web address, or a page of text on a button: small letters wouldn't help.
        if (fitting >= tooLarge || !fits(fitting.toSp())) {
            return size
        }
        while (tooLarge - fitting > 1) {
            val middle = (fitting + tooLarge) / 2
            if (fits(middle.toSp())) fitting = middle else tooLarge = middle
        }
        return fitting.toSp()
    }

    // Its longest word (intrinsics.minIntrinsicWidth) wouldn't tell: Android doesn't break "Warm-up" at its hyphen, but in the middle of "up".
    private fun TextLayoutResult.hasWholeWords(): Boolean {
        if (lineCount < 2) {
            return true
        }
        val places = BreakIterator.getLineInstance().apply { setText(layoutInput.text.text) }
        return (0 until lineCount - 1).all { places.isBoundary(getLineEnd(it)) }
    }

    private fun TextLayoutResult.isCut(): Boolean = hasVisualOverflow || (lineCount > 0 && isLineEllipsized(lineCount - 1))
}
