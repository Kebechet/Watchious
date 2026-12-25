package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.scale
import androidx.compose.ui.layout.HorizontalAlignmentLine
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.CircularProgressIndicatorDefaults
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Text
import kotlin.math.min

private val RING_SIZE = 60.dp
private val BAR_SPACING = 6.dp

// Clockwise from three o'clock: open for a quarter of the ring, around six o'clock.
private const val OPEN_RING_START = 135f
private const val OPEN_RING_END = 45f

private val BarMiddle = HorizontalAlignmentLine(::min)

// Where its texts show is in GaugeStyle.cs.
@Composable
internal fun WatchGauge(node: UiNode, modifier: Modifier) {
    val texts = GaugeTexts(node)
    val gauge = modifier.semantics(mergeDescendants = true) {
        progressBarRangeInfo = node.rangeInfo()
        texts.name?.let { contentDescription = it }
    }
    val value by rememberProgress(node, node.rangeInfo().fraction(), isBar = node.isBarGauge())
    // As in WatchProgressView, the indicators need a function that reads the value itself.
    val fraction = { value.value?.coerceIn(0f, 1f) ?: 0f }
    when (val style = node.attribute("Style")) {
        "Circular" -> RingGauge(node, fraction, texts, isOpen = true, gauge)
        "CircularCapacity" -> RingGauge(node, fraction, texts, isOpen = false, gauge)
        "Linear", "Automatic", null -> BarGauge(fraction, texts, gauge)
        "LinearCapacity" -> CapacityBarGauge(fraction, texts, gauge)
        else -> {
            reportUnknownValue(style, "Style", node.type)
            BarGauge(fraction, texts, gauge)
        }
    }
}

// C# keeps Value within From and Through.
private fun UiNode.rangeInfo(): ProgressBarRangeInfo {
    val from = attribute("From")?.toFloatOrNull() ?: 0f
    val through = maxOf(attribute("Through")?.toFloatOrNull() ?: 1f, from)
    return ProgressBarRangeInfo((attribute("Value")?.toFloatOrNull() ?: from).coerceIn(from, through), from..through)
}

private fun ProgressBarRangeInfo.fraction(): Float {
    val length = range.endInclusive - range.start
    return if (length > 0) (current - range.start) / length else 0f
}

private class GaugeTexts(node: UiNode) {
    val name = node.text("Text")
    val current = node.text("CurrentValueText")
    val minimum = node.text("MinimumText")
    val maximum = node.text("MaximumText")

    private fun UiNode.text(name: String): String? = attribute(name)?.takeIf { it.isNotEmpty() }
}

internal fun UiNode.isBarGauge(): Boolean = type == "Gauge" && attributes["Style"] != "Circular" && attributes["Style"] != "CircularCapacity"

// The ring grows with the text size in the watch's settings, and its texts with it.
@Composable
private fun RingGauge(node: UiNode, fraction: () -> Float, texts: GaugeTexts, isOpen: Boolean, modifier: Modifier) {
    val side = listOfNotNull(node.dimension("WidthRequest"), node.dimension("HeightRequest"), RING_SIZE.withTextSize).min()
    Box(modifier.size(side), contentAlignment = Alignment.Center) {
        // Its ends are where the texts of From and Through are, which the layout turns around. A closed ring runs clockwise in every language,
        // as Material's.
        val isMirrored = isOpen && LocalLayoutDirection.current == LayoutDirection.Rtl
        ProgressRing(
            progress = fraction,
            modifier = Modifier.fillMaxSize().scale(scaleX = if (isMirrored) -1f else 1f, scaleY = 1f),
            startAngle = if (isOpen) OPEN_RING_START else CircularProgressIndicatorDefaults.StartAngle,
            endAngle = if (isOpen) OPEN_RING_END else CircularProgressIndicatorDefaults.StartAngle,
            strokeWidth = side / 12,
        )
        val inside = if (isOpen) texts.current else texts.current ?: texts.name
        if (inside != null) {
            RingText(inside, largest = side * 0.32f, Modifier.width(side * 0.68f).silentIf(inside == texts.name), MaterialTheme.typography.numeralExtraSmall)
        }
        if (isOpen) {
            val style = MaterialTheme.typography.labelSmall
            Row(
                modifier = Modifier.align(Alignment.BottomCenter).width(side * 0.6f).offset(y = side * 0.02f),
                horizontalArrangement = Arrangement.spacedBy(side * 0.05f, Alignment.CenterHorizontally),
            ) {
                val range = listOfNotNull(texts.minimum, texts.maximum).ifEmpty { listOfNotNull(texts.name) }
                range.forEach { RingText(it, largest = side * 0.17f, Modifier.weight(1f, fill = false).silentIf(it == texts.name), style) }
            }
        }
    }
}

// The gauge's name, which TalkBack reads on the gauge itself.
private fun Modifier.silentIf(isName: Boolean): Modifier = if (isName) clearAndSetSemantics {} else this

// As large as fits.
@Composable
private fun RingText(text: String, largest: Dp, modifier: Modifier, style: TextStyle) {
    val color = LocalContentColor.current
    val sizes = with(LocalDensity.current) { TextAutoSize.StepBased(minFontSize = 6.dp.toSp(), maxFontSize = largest.toSp(), stepSize = 0.5.dp.toSp()) }
    BasicText(
        text = text,
        modifier = modifier,
        style = style.copy(textAlign = TextAlign.Center),
        color = { color },
        overflow = TextOverflow.Ellipsis,
        maxLines = 1,
        autoSize = sizes,
    )
}

@Composable
private fun BarGauge(fraction: () -> Float, texts: GaugeTexts, modifier: Modifier) {
    val style = MaterialTheme.typography.labelMedium
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(BAR_SPACING), Alignment.CenterVertically) {
        (texts.minimum ?: texts.current)?.let { Text(it, style = style, maxLines = 1) }
        ProgressBar(fraction, Modifier.weight(1f))
        texts.maximum?.let { Text(it, style = style, maxLines = 1) }
    }
}

@Composable
private fun CapacityBarGauge(fraction: () -> Float, texts: GaugeTexts, modifier: Modifier) {
    val style = MaterialTheme.typography.bodyMedium
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(BAR_SPACING)) {
        val besideBar = Modifier.alignBy { it.measuredHeight / 2 }
        texts.minimum?.let { Text(it, besideBar, style = style, maxLines = 1) }
        Column(Modifier.weight(1f).alignBy(BarMiddle)) {
            texts.name?.let { Text(it, Modifier.silentIf(true), style = style, textAlign = startOfLayout) }
            ProgressBar(fraction, Modifier.barMiddle())
            texts.current?.let { Text(it, color = MaterialTheme.colorScheme.onSurfaceVariant, style = style, textAlign = startOfLayout) }
        }
        texts.maximum?.let { Text(it, besideBar, style = style, maxLines = 1) }
    }
}

private fun Modifier.barMiddle(): Modifier = layout { measurable, constraints ->
    val bar = measurable.measure(constraints)
    layout(bar.width, bar.height, mapOf(BarMiddle to bar.height / 2)) { bar.place(0, 0) }
}
