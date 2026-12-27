package com.kebechet.watchious.host

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.takeOrElse
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.isSpecified
import androidx.compose.ui.unit.sp
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.LocalTextConfiguration
import androidx.wear.compose.material3.LocalTextStyle
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Typography

// The text of a Label and a Button (TextControl.cs).

@Composable
internal fun WatchLabel(node: UiNode, parent: LayoutParent, modifier: Modifier) {
    // As in MAUI, a text with an alignment of its own has the whole width to align in.
    val spansWidth = parent != LayoutParent.ROW && node.attribute("HorizontalTextAlignment") != null && !node.keepsOwnWidth()
    val style = node.attribute("Style")
    val isInSectionPart = LocalIsInSectionPart.current
    val text = node.shownText()
    val textStyle = node.textStyle(if (isInSectionPart && style == "Body") LocalTextStyle.current else MaterialTheme.typography.style(style))
    val color = node.textColor() ?: textStyle.color.takeOrElse { LocalContentColor.current }
    val digits = rememberRollingDigits(node)
    WatchText(
        text = text,
        modifier = modifier
            .hintOfDate(node, text)
            .then(if (spansWidth) Modifier.fillMaxWidth() else Modifier)
            .wrapContentHeight()
            .then(if (digits != null) Modifier.rolling(digits, color) else Modifier),
        color = color,
        style = if (node.isCounting() || digits != null) textStyle.copy(fontFeatureSettings = EQUAL_DIGITS) else textStyle,
        textAlign = node.textAlign(
            default = if (isInSectionPart) sectionTextAlign() else if (parent == LayoutParent.CARD) startOfLayout else TextAlign.Center,
        ),
        maxLines = node.maxLines() ?: Int.MAX_VALUE,
        overflow = node.textOverflow(),
        canBeCut = node.maxLines() != null,
        onTextLayout = digits?.onTextLayout,
    )
}

@Composable
internal fun UiNode.textStyle(style: TextStyle): TextStyle {
    val size = attribute("FontSize")?.toFloatOrNull()
    val attributes = flags("FontAttributes") { it == "Bold" || it == "Italic" }
    val decorations = flags("TextDecorations") { it == "Underline" || it == "Strikethrough" }.map {
        if (it == "Underline") TextDecoration.Underline else TextDecoration.LineThrough
    }
    return style.copy(
        fontFamily = fontFamily() ?: style.fontFamily,
        fontSize = size?.sp ?: style.fontSize,
        lineHeight = if (size != null && style.fontSize.isSpecified) size.sp * (style.lineHeight.value / style.fontSize.value) else style.lineHeight,
        fontWeight = if ("Bold" in attributes) FontWeight.Bold else style.fontWeight,
        fontStyle = if ("Italic" in attributes) FontStyle.Italic else style.fontStyle,
        textDecoration = if (decorations.isEmpty()) style.textDecoration else TextDecoration.combine(decorations),
    )
}

// The modes that cut a text give it one line, unless it has a MaxLines.
internal fun UiNode.maxLines(): Int? =
    attribute("MaxLines")?.toIntOrNull() ?: if (attribute("LineBreakMode") in listOf(null, "WordWrap")) null else 1

internal fun UiNode.textOverflow(): TextOverflow = when (val mode = attribute("LineBreakMode")) {
    "HeadTruncation" -> TextOverflow.StartEllipsis
    "MiddleTruncation" -> TextOverflow.MiddleEllipsis
    "TailTruncation", "WordWrap", null -> TextOverflow.Ellipsis
    else -> {
        reportUnknownValue(mode, "LineBreakMode", type)
        TextOverflow.Ellipsis
    }
}

// A header in the middle, as Material's ListHeader has it, or where the section starts.
@Composable
@ReadOnlyComposable
private fun sectionTextAlign(): TextAlign = if (LocalTextConfiguration.current.textAlign == TextAlign.Center) TextAlign.Center else startOfLayout

// The lines of a long text go where the control itself is.
@Composable
@ReadOnlyComposable
private fun UiNode.textAlign(default: TextAlign): TextAlign = when (val alignment = attribute("HorizontalTextAlignment")) {
    "Start" -> startOfLayout
    "Center" -> TextAlign.Center
    "End" -> endOfLayout
    else -> {
        if (alignment != null) {
            reportUnknownValue(alignment, "HorizontalTextAlignment", type)
        }
        when (horizontalOptions()) {
            LayoutOption.START -> startOfLayout
            LayoutOption.END -> endOfLayout
            LayoutOption.CENTER, LayoutOption.FILL -> TextAlign.Center
            null -> default
        }
    }
}

// "Bold, Italic", as C# writes the values of a [Flags] enum.
internal fun UiNode.flags(name: String, isKnown: (String) -> Boolean): List<String> {
    val (known, unknown) = attribute(name)?.split(", ").orEmpty().partition(isKnown)
    unknown.forEach { reportUnknownValue(it, name, type) }
    return known
}

private fun Typography.style(name: String?): TextStyle = when (name) {
    "Display" -> displayLarge
    "LargeTitle" -> displayMedium
    "Title" -> titleMedium
    "Headline" -> titleSmall
    "Body", null -> bodyMedium
    "Caption" -> bodySmall
    "Footnote" -> bodyExtraSmall
    "LargeNumeral" -> numeralLarge.copy(fontFeatureSettings = EQUAL_DIGITS)
    "Numeral" -> numeralMedium.copy(fontFeatureSettings = EQUAL_DIGITS)
    "SmallNumeral" -> numeralSmall.copy(fontFeatureSettings = EQUAL_DIGITS)
    else -> {
        reportUnknownValue(name, "Style", "Label")
        bodyMedium
    }
}

// Material's documentation says that its numerals have it, but its styles ask for the opposite.
private const val EQUAL_DIGITS = "tnum"

internal fun UiNode.joinedText(): String =
    children.filter { it.type == UiNode.TEXT_TYPE }.joinToString("") { it.text.orEmpty() }
