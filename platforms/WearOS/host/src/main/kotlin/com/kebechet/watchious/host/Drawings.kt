package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Canvas
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Matrix
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathEffect
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Fill as Filled
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.TextMeasurer
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.MaterialTheme
import kotlin.math.ceil

// A GraphicsView: what the app's C# drew, which RecordingCanvas.cs wrote down step by step.
@Composable
internal fun WatchDrawing(node: UiNode, modifier: Modifier) {
    val value = node.attribute("Drawing").orEmpty()
    val theme = MaterialTheme.colorScheme
    val lines = remember(value) { value.lines().map { it.split('\t') } }
    val families = lines.filter { it[0] == "text" }.map { it.getOrElse(4) { "" } }.distinct().filter { it.isNotEmpty() }
        .associateWith { appFontFamily(it, node.type) }
    val drawing = remember(lines, theme, families) {
        parseDrawing(lines, theme, families) { reportUnknownValue(it, "Drawing", node.type) }
    }
    val style = MaterialTheme.typography.bodyMedium
    val measurer = rememberTextMeasurer()
    // It can't be known what of it could be left out there, so it is only darker, as a picture is.
    val opacity = if (LocalIsAmbient.current) DIMMED_PICTURE_ALPHA else 1f
    Spacer(modifier.size(drawing.size.width.dp, drawing.size.height.dp).clipToBounds().drawWithCache {
        val scale = minOf(size.width / drawing.size.width, size.height / drawing.size.height)
        val left = (size.width - drawing.size.width * scale) / 2
        val top = (size.height - drawing.size.height * scale) / 2
        val steps = if (scale > 0 && scale.isFinite()) drawing.steps.map { it.prepare(measurer, style, scale, opacity) } else emptyList()
        onDrawBehind {
            val canvas = drawContext.canvas
            canvas.save()
            canvas.translate(left, top)
            canvas.scale(scale, scale)
            steps.forEach { it(canvas) }
            canvas.restore()
        }
    })
}

private class Drawing(val size: Size, val steps: List<DrawingStep>)

private typealias Draw = DrawScope.(Canvas) -> Unit

private sealed interface DrawingStep {
    fun prepare(measurer: TextMeasurer, style: TextStyle, scale: Float, opacity: Float): Draw
}

private class Simple(private val draw: Draw) : DrawingStep {
    override fun prepare(measurer: TextMeasurer, style: TextStyle, scale: Float, opacity: Float): Draw = draw
}

private class Form(private val path: Path, private val brush: Brush, private val alpha: Float, private val stroke: Stroke?) : DrawingStep {
    override fun prepare(measurer: TextMeasurer, style: TextStyle, scale: Float, opacity: Float): Draw =
        { drawPath(path, brush, alpha * opacity, stroke ?: Filled) }
}

// place has the text's x and y, or also the width and height of the rectangle it is in.
private class Words(
    private val text: String,
    private val place: List<Float>,
    private val alignment: List<String>,
    private val color: Color,
    private val alpha: Float,
    private val fontSize: Float,
    private val weight: Int,
    private val family: FontFamily?,
) : DrawingStep {
    // Measured as large as it is shown, as letters aren't only smaller or larger ones of the same form.
    override fun prepare(measurer: TextMeasurer, style: TextStyle, scale: Float, opacity: Float): Draw {
        val width = place.getOrNull(2)?.let { ceil(it * scale).toInt() }
        val layout = measurer.measure(
            text = text,
            style = style.copy(
                fontSize = (fontSize * scale).sp,
                lineHeight = TextUnit.Unspecified,
                fontWeight = FontWeight(weight.coerceIn(1, 1000)),
                fontFamily = family ?: style.fontFamily,
                textAlign = when (alignment[0]) {
                    "Left" -> TextAlign.Left
                    "Right" -> TextAlign.Right
                    else -> TextAlign.Center
                },
            ),
            constraints = if (width == null) Constraints() else Constraints(minWidth = width, maxWidth = width),
            layoutDirection = LayoutDirection.Ltr,
            // The drawing's texts don't follow the watch's text size, as nothing else in it does.
            density = Density(1f, 1f),
        )
        val start = Offset(place[0], place[1]) + offsetOf(layout) / scale
        return { canvas ->
            canvas.save()
            canvas.translate(start.x, start.y)
            canvas.scale(1 / scale, 1 / scale)
            drawText(layout, color, alpha = alpha * opacity)
            canvas.restore()
        }
    }

    private fun offsetOf(layout: TextLayoutResult): Offset {
        if (place.size == 2) {
            val before = when (alignment[0]) {
                "Left" -> 0f
                "Right" -> layout.size.width.toFloat()
                else -> layout.size.width / 2f
            }
            return Offset(-before, -layout.firstBaseline)
        }
        val rest = place[3] * layout.size.width / place[2] - layout.size.height
        return Offset(0f, if (alignment[1] == "Top") 0f else if (alignment[1] == "Bottom") rest else rest / 2)
    }
}

private fun parseDrawing(
    lines: List<List<String>>,
    theme: ColorScheme,
    families: Map<String, FontFamily?>,
    report: (String) -> Unit,
): Drawing {
    val size = lines[0][0].numbers()
    val steps = lines.drop(1).mapNotNull { parts -> parseStep(parts, theme, families).also { if (it == null) report(parts.joinToString(" ")) } }
    return if (size?.size == 2) Drawing(Size(size[0], size[1]), steps) else Drawing(Size.Zero, emptyList()).also { report(lines[0][0]) }
}

// Null for one that this host doesn't know.
private fun parseStep(parts: List<String>, theme: ColorScheme, families: Map<String, FontFamily?>): DrawingStep? {
    val alpha = parts.getOrNull(1)?.toFloatOrNull() ?: 1f
    return when (parts[0]) {
        "save" -> Simple { it.save() }
        "restore" -> Simple { it.restore() }
        "transform" -> parts[1].numbers()?.takeIf { it.size == 6 }?.let { numbers ->
            val matrix = matrixOf(numbers)
            Simple { it.concat(matrix) }
        }
        "clip" -> pathOf(parts[1])?.let { path -> Simple { it.clipPath(path) } }
        "fill" -> {
            val brush = parseFill(parts[2].split(' '), theme, LayoutDirection.Ltr) ?: return null
            val area = if (parts[3].isEmpty()) Rect.Zero else parts[3].numbers()?.takeIf { it.size == 4 }?.let { Rect(Offset(it[0], it[1]), Size(it[2], it[3])) }
            Form(pathOf(parts[4]) ?: return null, brush.brushIn(area ?: return null), alpha, stroke = null)
        }
        "line" -> {
            val color = theme.parseColor(parts[2]) ?: return null
            Form(pathOf(parts[4]) ?: return null, SolidColor(color), alpha, parseStroke(parts[3].split(' ')) ?: return null)
        }
        "text" -> {
            val font = parts[3].numbers()?.takeIf { it.size == 2 } ?: return null
            val place = parts[5].split(' ')
            val numbers = place.mapNotNull { it.toFloatOrNull() }
            val alignment = place.drop(numbers.size)
            if (numbers.size != 2 * alignment.size) {
                return null
            }
            val color = theme.parseColor(parts[2]) ?: return null
            // C# sends a new line as this, as a line of its own is another step.
            Words(parts[6].replace('\u2028', '\n'), numbers, alignment, color, alpha, font[0], font[1].toInt(), families[parts[4]])
        }
        else -> null
    }
}

private fun parseStroke(parts: List<String>): Stroke? {
    val numbers = (parts.take(1) + parts.drop(3)).joinToString(" ").numbers()?.takeIf { it.size >= 3 } ?: return null
    val dashes = numbers.drop(3).toFloatArray()
    return Stroke(
        width = numbers[0],
        miter = numbers[1],
        cap = when (parts[1]) {
            "Butt" -> StrokeCap.Butt
            "Round" -> StrokeCap.Round
            "Square" -> StrokeCap.Square
            else -> return null
        },
        join = when (parts[2]) {
            "Miter" -> StrokeJoin.Miter
            "Round" -> StrokeJoin.Round
            "Bevel" -> StrokeJoin.Bevel
            else -> return null
        },
        pathEffect = if (dashes.isEmpty()) null else PathEffect.dashPathEffect(dashes, numbers[2]),
    )
}

private fun pathOf(geometry: String): Path? = parseGeometry(geometry, stretch = "None")?.path(Size.Zero, density = 1f, inset = 0f)

// From the three rows of two numbers of a Matrix3x2 to one of 4 by 4.
private fun matrixOf(numbers: List<Float>) = Matrix().apply {
    this[0, 0] = numbers[0]
    this[0, 1] = numbers[1]
    this[1, 0] = numbers[2]
    this[1, 1] = numbers[3]
    this[3, 0] = numbers[4]
    this[3, 1] = numbers[5]
}

private fun String.numbers(): List<Float>? = split(' ').map { it.toFloatOrNull() ?: return null }
