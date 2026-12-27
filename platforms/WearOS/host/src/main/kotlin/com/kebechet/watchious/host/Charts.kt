package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.height
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.CacheDrawScope
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.RoundRect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.MaterialTheme
import kotlin.math.abs

private val DEFAULT_HEIGHT = 100.dp
private val GAP = 4.dp

// A Chart: C# says where everything is, as parts of the area of the marks (ChartDrawing.cs). How much of the control that area takes depends
// on the values beside and below it, which are as large as the user's text size makes them.
@Composable
internal fun WatchChart(node: UiNode, modifier: Modifier) {
    val marks = node.attribute("Marks").orEmpty()
    val xLabels = node.attribute("XLabels").orEmpty()
    val yLabels = node.attribute("YLabels").orEmpty()
    val theme = MaterialTheme.colorScheme
    val chart = remember(marks, theme) { parseChart(marks, theme) { reportUnknownValue(it, "Marks", node.type) } }
    val xAxis = remember(xLabels) { parseLabels(xLabels) }
    val yAxis = remember(yLabels) { parseLabels(yLabels) }
    val measurer = rememberTextMeasurer()
    val style = MaterialTheme.typography.bodyExtraSmall.copy(color = theme.onSurfaceVariant)
    val isAmbient = LocalIsAmbient.current
    Spacer(modifier.height(DEFAULT_HEIGHT).clipToBounds().drawWithCache {
        val xTexts = xAxis.map { measurer.measure(it.text, style, maxLines = 1) }
        val yTexts = yAxis.map { measurer.measure(it.text, style, maxLines = 1) }
        val area = areaOf(chart.reach.dp.toPx(), xTexts, yTexts)
        val alpha = if (isAmbient) DIMMED_PICTURE_ALPHA else 1f
        if (area.width <= 0 || area.height <= 0) {
            return@drawWithCache onDrawBehind {}
        }
        // Each in the middle below its place, but not beyond the ends of the axis.
        val end = if (yTexts.isEmpty()) size.width else area.right
        val starts = xAxis.zip(xTexts) { label, text ->
            (area.left + label.place * area.width - text.size.width / 2f).coerceAtMost(end - text.size.width).coerceAtLeast(0f)
        }
        val shownX = xAxis.indices.thinned { first, second -> starts[second] - starts[first] >= xTexts[first].size.width + 2 * GAP.toPx() }
        val shownY = yAxis.indices.thinned { first, second -> abs(yAxis[first].place - yAxis[second].place) * area.height >= yTexts[first].size.height }
        val steps = chart.marks.map { it.prepare(this, area.size, isAmbient) }
        val noteStyle = style.copy(color = theme.onSurface)
        val notes = chart.notes.map { note -> measurer.measure(note.text, noteStyle, maxLines = 1).let { it to note.placeOf(it, area, this) } }
        val reach = chart.reach.dp.toPx()
        val line = 0.5.dp.toPx()
        onDrawBehind {
            for (index in shownY) {
                val y = area.top + yAxis[index].place * area.height
                if (yAxis[index].hasLine) {
                    drawLine(theme.outlineVariant, Offset(0f, y), Offset(area.right + reach, y), line, alpha = alpha)
                }
                drawText(yTexts[index], topLeft = Offset(size.width - yTexts[index].size.width, y - yTexts[index].size.height / 2f), alpha = alpha)
            }
            for (index in shownX) {
                val x = area.left + xAxis[index].place * area.width
                if (xAxis[index].hasLine) {
                    drawLine(theme.outlineVariant, Offset(x, area.top), Offset(x, area.bottom), line, alpha = alpha)
                }
                drawText(xTexts[index], topLeft = Offset(starts[index], size.height - xTexts[index].size.height), alpha = alpha)
            }
            // A line that goes along the end of the area is as thick as anywhere else.
            clipRect(area.left - reach, area.top - reach, area.right + reach, area.bottom + reach) {
                translate(area.left, area.top) { steps.forEach { it(alpha) } }
            }
            notes.forEach { (text, place) -> drawText(text, topLeft = place, alpha = alpha) }
        }
    })
}

// The area of the marks: the values of the Y axis are at its right, in the middle of their lines, those of the X axis below it.
private fun CacheDrawScope.areaOf(reach: Float, xTexts: List<TextLayoutResult>, yTexts: List<TextLayoutResult>): Rect {
    val half = (yTexts.maxOfOrNull { it.size.height } ?: 0) / 2f
    val beside = yTexts.maxOfOrNull { it.size.width + GAP.toPx() } ?: 0f
    val below = xTexts.maxOfOrNull { it.size.height.toFloat() } ?: 0f
    return Rect(reach, maxOf(reach, half), size.width - beside - reach, size.height - maxOf(below + reach, half))
}

// All of them, or every second one, every third one and so on, until they have room beside each other.
private fun IntRange.thinned(fits: (Int, Int) -> Boolean): List<Int> =
    (1..last + 1).asSequence().map { step -> filter { it % step == 0 } }
        .firstOrNull { shown -> shown.zipWithNext().all { (first, second) -> fits(first, second) } }.orEmpty()

private class AxisLabel(val place: Float, val hasLine: Boolean, val text: String)

// reach is how far lines and points go beyond their place, in dp.
private class ParsedChart(val reach: Float, val marks: List<ChartMark>, val notes: List<Note>)

private class Note(val isAcross: Boolean, val place: Float, val text: String) {
    // Above a line from left to right and after one from top to bottom, or on its other side at the end of the chart.
    fun placeOf(layout: TextLayoutResult, area: Rect, density: Density): Offset = with(density) {
        if (isAcross) {
            val y = area.top + place * area.height
            val above = y - layout.size.height - 1.dp.toPx()
            Offset(area.left, if (above >= 0) above else y + 1.dp.toPx())
        } else {
            val x = area.left + place * area.width
            val after = x + GAP.toPx()
            Offset(if (after + layout.size.width <= area.right) after else maxOf(x - GAP.toPx() - layout.size.width, 0f), area.top)
        }
    }
}

private typealias DrawMark = DrawScope.(Float) -> Unit

private fun interface ChartMark {
    fun prepare(density: Density, size: Size, isAmbient: Boolean): DrawMark
}

private fun drawing(draw: DrawMark): DrawMark = draw

private fun parseLabels(value: String): List<AxisLabel> = value.split('\n').mapNotNull { line ->
    val parts = line.split('\t')
    parts[0].toFloatOrNull()?.let { AxisLabel(it, parts[1] == "1", parts[2]) }
}

private fun parseChart(value: String, theme: ColorScheme, report: (String) -> Unit): ParsedChart {
    val lines = value.split('\n').map { it.split('\t') }
    val notes = mutableListOf<Note>()
    val marks = lines.drop(1).mapNotNull { parts ->
        if (parts[0] == "note") {
            notes += Note(isAcross = parts[1] == "y", parts[2].toFloatOrNull() ?: 0f, parts[3])
            null
        } else {
            parseMark(parts, theme).also { if (it == null) report(parts.joinToString(" ")) }
        }
    }
    return ParsedChart(lines[0][0].toFloatOrNull() ?: 0f, marks, notes)
}

// Null for one that this host doesn't know.
private fun parseMark(parts: List<String>, theme: ColorScheme): ChartMark? = when (parts[0]) {
    "area" -> {
        val opacity = parts[1].toFloatOrNull() ?: 1f
        val brush = parseBrush(parts[2], theme)
        val geometry = parseGeometry(parts[3], stretch = "Fill")
        if (brush == null || geometry == null) null else ChartMark { density, size, isAmbient ->
            val path = geometry.path(size, density.density, inset = 0f)
            val fill = brush(size)
            // Most of the dimmed screen has to stay black.
            drawing { alpha -> if (!isAmbient) drawPath(path, fill, alpha * opacity) }
        }
    }
    "line" -> {
        val brush = parseBrush(parts[1], theme)
        val width = parts[2].toFloatOrNull()
        val dashes = parts[3].split(' ').mapNotNull { it.toFloatOrNull() }
        val geometry = parseGeometry(parts[4], stretch = "Fill")
        if (brush == null || width == null || geometry == null) null else ChartMark { density, size, isAmbient ->
            val path = geometry.path(size, density.density, inset = 0f)
            val fill = brush(size)
            val stroke = with(density) {
                Stroke(
                    width = minOf(width.dp, if (isAmbient) THIN_STROKE else width.dp).toPx(),
                    cap = if (dashes.isEmpty()) StrokeCap.Round else StrokeCap.Butt,
                    join = StrokeJoin.Round,
                    pathEffect = if (dashes.isEmpty()) null else PathEffect.dashPathEffect(FloatArray(dashes.size) { dashes[it] * width.dp.toPx() }),
                )
            }
            drawing { alpha -> drawPath(path, fill, alpha, stroke) }
        }
    }
    "bars" -> {
        val brush = parseBrush(parts[1], theme)
        val radius = parts[2].toFloatOrNull()
        val edges = parts[3].split(' ').mapNotNull { it.toFloatOrNull() }.chunked(4)
        if (brush == null || radius == null || edges.any { it.size < 4 }) null else ChartMark { density, size, isAmbient ->
            // On the dimmed screen only their outline.
            val line = with(density) { 1.dp.toPx() }
            val path = Path()
            for ((left, top, right, bottom) in edges) {
                val place = Rect(left * size.width, top * size.height, right * size.width, bottom * size.height)
                val bar = if (isAmbient && place.minDimension > line) place.deflate(line / 2) else place
                path.addRoundRect(RoundRect(bar, CornerRadius(with(density) { radius.dp.toPx() }.coerceAtMost(bar.minDimension / 2))))
            }
            val fill = brush(size)
            drawing { alpha -> if (isAmbient) drawPath(path, fill, alpha, Stroke(line)) else drawPath(path, fill, alpha) }
        }
    }
    "points" -> {
        val brush = parseBrush(parts[1], theme)
        val diameter = parts[2].toFloatOrNull()
        val points = parts[3].split(' ').mapNotNull { it.toFloatOrNull() }.chunked(2)
        if (brush == null || diameter == null || points.any { it.size < 2 }) null else ChartMark { density, size, _ ->
            val fill = brush(size)
            val radius = with(density) { diameter.dp.toPx() / 2 }
            drawing { alpha -> points.forEach { (x, y) -> drawCircle(fill, radius, Offset(x * size.width, y * size.height), alpha) } }
        }
    }
    else -> null
}

private fun parseBrush(value: String, theme: ColorScheme): ((Size) -> Brush)? =
    parseFill(value.split(' '), theme, LayoutDirection.Ltr)?.let { fill -> { size -> fill.brushIn(Rect(Offset.Zero, size)) } }
