package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.LinearGradientShader
import androidx.compose.ui.graphics.RadialGradientShader
import androidx.compose.ui.graphics.Shader
import androidx.compose.ui.graphics.ShaderBrush
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.LayoutDirection
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.MaterialTheme

// The page drawn on its background. The same Box with or without one keeps the page's state when the background changes.
@Composable
internal fun PageBackground(page: UiNode, content: @Composable () -> Unit) {
    val area = remember { ScreenArea() }
    Box(Modifier.fillMaxSize().onGloballyPositioned { area.coordinates = it }.then(page.drawnBackground(animation = "BackgroundAnimation"))) {
        CompositionLocalProvider(LocalScreenArea provides area, content = content)
    }
}

// For a control with a shape of its own. From one brush to another kind it changes at once.
@Composable
internal fun UiNode.background(): Brush? {
    val move = movingBackground("Animation")
    return ((move.value as? BrushFill) ?: (move.to as? BrushFill))?.brush
}

// A rectangle behind the page or the control. While it changes, only that is drawn again.
@Composable
internal fun UiNode.drawnBackground(animation: String): Modifier {
    val move = movingBackground(animation)
    if (move.to == null && !move.isAnimated) {
        return Modifier
    }
    return Modifier.drawBehind { move.value?.draw(alpha = 1f) { brush, alpha -> drawRect(brush, alpha = alpha) } }
}

// The Background of a page or a control as C# resolved it (Brush.ToProtocol): a color (parseColor), or "linear x1 y1 x2 y2" or
// "radial cx cy r" followed by each stop's color and offset. Points are relative to what it is drawn on, and a radial radius is a
// fraction of the longer side, as in MAUI. In a right-to-left layout it is turned around like what is on it, as SwiftUI does by itself.
// There is none on the dimmed screen.
@Composable
private fun UiNode.movingBackground(animation: String): Move<Fill?> =
    movingFill("Background", animation, LocalLayoutDirection.current) { null }

// Any attribute with such a brush, which onDimmedScreen changes there.
@Composable
internal fun UiNode.movingFill(
    name: String,
    animation: String,
    direction: LayoutDirection,
    onDimmedScreen: (BrushFill) -> Fill?,
): Move<Fill?> {
    val value = attribute(name)
    val theme = MaterialTheme.colorScheme
    val isAmbient = LocalIsAmbient.current
    val fill = remember(value, theme, isAmbient, direction) {
        val lit = if (value.isNullOrEmpty()) null else parseFill(value.split(' '), theme, direction) ?: run {
            reportUnknownValue(value, name, type)
            null
        }
        if (lit != null && isAmbient) onDimmedScreen(lit) else lit
    }
    return rememberMove(fill, animation(animation), ::between)
}

internal sealed interface Fill {
    fun draw(alpha: Float, paint: (Brush, Float) -> Unit)
}

internal enum class FillShape(val numberCount: Int) { COLOR(0), LINEAR(4), RADIAL(3) }

internal data class BrushFill(val shape: FillShape, val numbers: List<Float>, val colors: List<Color>, val offsets: List<Float>) : Fill {
    val brush: Brush = if (shape == FillShape.COLOR) SolidColor(colors[0]) else object : ShaderBrush() {
        override fun createShader(size: Size): Shader = shader(Rect(Offset.Zero, size))
    }

    // Relative to a part of what it is drawn on.
    fun brushIn(area: Rect): Brush = if (shape == FillShape.COLOR) brush else object : ShaderBrush() {
        override fun createShader(size: Size): Shader = shader(area)
    }

    override fun draw(alpha: Float, paint: (Brush, Float) -> Unit) = paint(brush, alpha)

    fun dimmed(): BrushFill = copy(colors = colors.map { it.dimmed() })

    private fun shader(area: Rect): Shader = if (shape == FillShape.LINEAR) {
        LinearGradientShader(
            from = area.pointAt(numbers[0], numbers[1]),
            to = area.pointAt(numbers[2], numbers[3]),
            colors = colors,
            colorStops = offsets,
        )
    } else {
        RadialGradientShader(
            center = area.pointAt(numbers[0], numbers[1]),
            // Android refuses a radius of 0.
            radius = maxOf(numbers[2] * maxOf(area.width, area.height), 0.5f),
            colors = colors,
            colorStops = offsets,
        )
    }
}

private fun Rect.pointAt(across: Float, down: Float) = Offset(left + across * width, top + down * height)

private class FadingFill(private val from: Fill?, private val to: Fill?, private val progress: Float) : Fill {
    override fun draw(alpha: Float, paint: (Brush, Float) -> Unit) {
        from?.draw(alpha * (1 - progress), paint)
        to?.draw(alpha * progress, paint)
    }
}

private fun between(from: Fill?, to: Fill?, progress: Float): Fill? {
    val share = progress.coerceIn(0f, 1f)
    if (from !is BrushFill || to !is BrushFill || from.shape != to.shape || from.colors.size != to.colors.size) {
        return FadingFill(from, to, share)
    }
    return BrushFill(
        to.shape,
        from.numbers.zip(to.numbers) { start, end -> between(start, end, share) },
        from.colors.zip(to.colors) { start, end -> lerp(start, end, share) },
        from.offsets.zip(to.offsets) { start, end -> between(start, end, share) },
    )
}

internal fun parseFill(parts: List<String>, theme: ColorScheme, direction: LayoutDirection): BrushFill? {
    if (parts.size == 1) {
        return theme.parseColor(parts[0])?.let { BrushFill(FillShape.COLOR, emptyList(), listOf(it), emptyList()) }
    }

    val shape = when (parts[0]) {
        "linear" -> FillShape.LINEAR
        "radial" -> FillShape.RADIAL
        else -> return null
    }
    val stops = parts.drop(1 + shape.numberCount)
    if (stops.size < 4 || stops.size % 2 != 0) {
        return null
    }

    val places = parts.subList(1, 1 + shape.numberCount).map { it.toFloatOrNull() ?: return null }
    // Each x is the first number of its point.
    val isX = { index: Int -> index == 0 || shape == FillShape.LINEAR && index == 2 }
    val numbers = if (direction == LayoutDirection.Rtl) places.mapIndexed { index, place -> if (isX(index)) 1 - place else place } else places
    val colors = stops.filterIndexed { index, _ -> index % 2 == 0 }.map { theme.parseColor(it) ?: return null }
    val offsets = stops.filterIndexed { index, _ -> index % 2 == 1 }.map { it.toFloatOrNull() ?: return null }
    return BrushFill(shape, numbers, colors, offsets)
}
