package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.RoundRect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.PathFillType
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp

// The shapes of Watchious.Controls.Shapes, whose outline C# sends as numbers (Shape.cs). Their left and right stay where they are when the
// layout runs from right to left.

private val DEFAULT_SIZE = 40.dp

@Composable
internal fun WatchShape(node: UiNode, modifier: Modifier) {
    val geometry = node.geometry()
    val isAmbient = LocalIsAmbient.current
    val thickness = node.dimension("StrokeThickness") ?: 1.dp
    val animation = node.animation()
    val form = rememberMove(geometry, animation, ::between)
    val width = rememberMove(thickness.value, animation, ::between)
    val fill = node.movingFill("Fill", "Animation", LayoutDirection.Ltr) { it.dimmed() }
    val stroke = node.movingFill("Stroke", "Animation", LayoutDirection.Ltr) { it.dimmed() }
    val pen = node.pen()
    val size = geometry.size(if (stroke.to == null) 0.dp else thickness)
    val clip = if (geometry.stretch == "UniformToFill") Modifier.clipToBounds() else Modifier
    Spacer(modifier.size(size).then(clip).drawWithCache {
        val line = if (stroke.value == null) 0f else width.value.dp.toPx()
        val path = form.value.path(this.size, density, inset = line / 2)
        // Most of the dimmed screen has to stay black, so a line there is thin, and what is only filled gets one around it.
        val outline = if (isAmbient && line == 0f) form.value.path(this.size, density, inset = THIN_STROKE.toPx() / 2) else path
        val drawnLine = if (isAmbient) minOf(line, THIN_STROKE.toPx()) else line
        onDrawBehind {
            if (!isAmbient) {
                fill.value?.draw(alpha = 1f) { brush, alpha -> drawPath(path, brush, alpha) }
            } else if (line == 0f) {
                fill.value?.draw(alpha = 1f) { brush, alpha -> drawPath(outline, brush, alpha, Stroke(THIN_STROKE.toPx())) }
            }
            if (line > 0) {
                stroke.value?.draw(alpha = 1f) { brush, alpha -> drawPath(path, brush, alpha, pen.stroke(drawnLine, line)) }
            }
        }
    })
}

private class Pen(val cap: StrokeCap, val join: StrokeJoin, val dashes: List<Float>) {
    // The dashes are multiples of the width that the page asked for.
    fun stroke(width: Float, requestedWidth: Float) = Stroke(
        width = width,
        // As in SwiftUI and MAUI.
        miter = 10f,
        cap = cap,
        join = join,
        pathEffect = if (dashes.isEmpty()) null else PathEffect.dashPathEffect(FloatArray(dashes.size) { dashes[it] * requestedWidth }),
    )
}

@Composable
private fun UiNode.pen(): Pen {
    val cap = attribute("StrokeLineCap")
    val join = attribute("StrokeLineJoin")
    val dashes = attribute("StrokeDashArray")
    return remember(cap, join, dashes) {
        Pen(
            cap = when (cap) {
                "Flat", null -> StrokeCap.Butt
                "Square" -> StrokeCap.Square
                "Round" -> StrokeCap.Round
                else -> StrokeCap.Butt.also { reportUnknownValue(cap, "StrokeLineCap", type) }
            },
            join = when (join) {
                "Miter", null -> StrokeJoin.Miter
                "Bevel" -> StrokeJoin.Bevel
                "Round" -> StrokeJoin.Round
                else -> StrokeJoin.Miter.also { reportUnknownValue(join, "StrokeLineJoin", type) }
            },
            dashes = dashes.orEmpty().split(' ').mapNotNull { it.toFloatOrNull() },
        )
    }
}

// kind is "rectangle" with the radii of its corners from the top left one clockwise, "ellipse", "arc" with its start and length in degrees
// clockwise from the top, or how a path is filled ("EvenOdd", "Nonzero"). A path has the letters of its commands, and in front of their
// numbers its left, top, right and bottom end.
internal data class Geometry(val kind: String, val numbers: List<Float>, val commands: String = "", val stretch: String = "None") {
    private val isPath: Boolean
        get() = commands.isNotEmpty()

    // A path that isn't scaled takes the room from the control's top left to its furthest point.
    fun size(thickness: Dp): DpSize {
        if (!isPath || stretch != "None") {
            return DpSize(DEFAULT_SIZE, DEFAULT_SIZE)
        }
        return DpSize((numbers[2].dp + thickness / 2).coerceAtLeast(0.dp), (numbers[3].dp + thickness / 2).coerceAtLeast(0.dp))
    }

    // density is how many pixels one of C#'s units has.
    fun path(size: Size, density: Float, inset: Float): Path {
        val area = Rect(Offset.Zero, size).deflate(inset.coerceAtMost(size.minDimension / 2))
        val path = Path()
        when {
            isPath -> path.addCommands(area, density)
            kind == "rectangle" -> path.addRoundRect(area.withCorners(density, inset))
            kind == "ellipse" -> path.addOval(area)
            else -> path.addArc(area, numbers[0] - 90, numbers[1])
        }
        return path
    }

    private fun Rect.withCorners(density: Float, inset: Float): RoundRect {
        val corners = numbers.map { CornerRadius((it * density - inset).coerceIn(0f, minDimension / 2)) }
        return RoundRect(this, topLeft = corners[0], topRight = corners[1], bottomRight = corners[2], bottomLeft = corners[3])
    }

    private fun Path.addCommands(area: Rect, density: Float) {
        fillType = if (kind == "Nonzero") PathFillType.NonZero else PathFillType.EvenOdd
        val (left, top, right, bottom) = numbers
        val scale = scale(area.size, Size(right - left, bottom - top), density)
        val start = if (stretch == "None") {
            Offset.Zero
        } else {
            Offset(
                area.center.x - (left + right) / 2 * scale.width,
                area.center.y - (top + bottom) / 2 * scale.height,
            )
        }
        var index = 4
        val x = { start.x + numbers[index++] * scale.width }
        val y = { start.y + numbers[index++] * scale.height }
        for (command in commands) {
            when (command) {
                'M' -> moveTo(x(), y())
                'L' -> lineTo(x(), y())
                'C' -> cubicTo(x(), y(), x(), y(), x(), y())
                else -> close()
            }
        }
    }

    // A path without a width or height, such as a straight line, has nothing to scale there.
    private fun scale(area: Size, path: Size, density: Float): Size {
        if (stretch == "None") {
            return Size(density, density)
        }
        val across = if (path.width > 0) area.width / path.width else null
        val down = if (path.height > 0) area.height / path.height else null
        if (stretch == "Fill") {
            return Size(across ?: 1f, down ?: 1f)
        }
        val both = listOfNotNull(across, down)
        val scale = (if (stretch == "UniformToFill") both.maxOrNull() else both.minOrNull()) ?: 1f
        return Size(scale, scale)
    }
}

private fun between(from: Geometry, to: Geometry, progress: Float): Geometry {
    if (from.kind != to.kind || from.commands != to.commands || from.stretch != to.stretch) {
        return to
    }
    return to.copy(numbers = from.numbers.zip(to.numbers) { start, end -> between(start, end, progress) })
}

private val STRETCHES = setOf("None", "Fill", "Uniform", "UniformToFill")

@Composable
private fun UiNode.geometry(): Geometry {
    val value = attribute("Geometry").orEmpty()
    val stretch = attribute("Stretch") ?: "None"
    return remember(value, stretch) {
        if (stretch !in STRETCHES) {
            reportUnknownValue(stretch, "Stretch", type)
        }
        parseGeometry(value, stretch) ?: Geometry("rectangle", listOf(0f, 0f, 0f, 0f)).also { reportUnknownValue(value, "Geometry", type) }
    }
}

internal fun parseGeometry(value: String, stretch: String): Geometry? {
    val parts = value.split(' ')
    if (parts[0] == "path") {
        val rest = parts.drop(2)
        val numbers = rest.mapNotNull { it.toFloatOrNull() }
        val commands = rest.filter { it.toFloatOrNull() == null }.joinToString("")
        val count = 4 + commands.sumOf { NUMBERS_OF_COMMAND[it] ?: return null }
        // Without commands it is an empty one.
        return if (numbers.size == count) Geometry(parts[1], numbers, commands.ifEmpty { "Z" }, stretch) else null
    }
    val numbers = parts.drop(1).map { it.toFloatOrNull() ?: return null }
    return if (NUMBERS_OF_KIND[parts[0]] == numbers.size) Geometry(parts[0], numbers) else null
}

private val NUMBERS_OF_KIND = mapOf("rectangle" to 4, "ellipse" to 0, "arc" to 2)
private val NUMBERS_OF_COMMAND = mapOf('M' to 2, 'L' to 2, 'C' to 6, 'Z' to 0)
