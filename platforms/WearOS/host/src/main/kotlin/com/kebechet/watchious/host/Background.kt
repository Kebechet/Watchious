package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.LinearGradientShader
import androidx.compose.ui.graphics.RadialGradientShader
import androidx.compose.ui.graphics.Shader
import androidx.compose.ui.graphics.ShaderBrush
import androidx.compose.ui.graphics.SolidColor
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.MaterialTheme

// Whether the watch shows the dimmed always-on screen, which C#'s WearOSAmbientMode reports (WatchiousComposeHost.setAmbient).
internal val LocalIsAmbient = compositionLocalOf { false }

// The page drawn on its background, which is left black (the AppScaffold's) on the always-on screen, as Wear OS
// requires there. The same Box with or without a background keeps the page's state when the background changes.
@Composable
internal fun PageBackground(page: UiNode, content: @Composable () -> Unit) {
    val brush = page.background()
    val isAmbient = LocalIsAmbient.current
    Box(Modifier.fillMaxSize().drawBehind { if (brush != null && !isAmbient) drawRect(brush) }) {
        content()
    }
}

// The Background of a page or a control as C# resolved it (Brush.ToProtocol): a color (parseColor), or "linear x1 y1 x2 y2" or
// "radial cx cy r" followed by each stop's color and offset. Points are relative to what it is drawn on, and a radial radius is a
// fraction of the longer side, as in MAUI.
@Composable
internal fun UiNode.background(): Brush? {
    val value = attribute("Background")
    val theme = MaterialTheme.colorScheme
    return remember(value, theme) {
        if (value.isNullOrEmpty()) null else parseBrush(value.split(' '), theme) ?: run {
            reportUnknownValue(value, "Background", type)
            null
        }
    }
}

private fun parseBrush(parts: List<String>, theme: ColorScheme): Brush? {
    if (parts.size == 1) {
        return theme.parseColor(parts[0])?.let(::SolidColor)
    }

    return when (parts[0]) {
        "linear" -> {
            if (parts.size < 5) return null
            val numbers = parts.slice(1..4).map { it.toFloatOrNull() ?: return null }
            gradient(parts.drop(5), theme) { size, colors, offsets ->
                LinearGradientShader(
                    from = Offset(numbers[0] * size.width, numbers[1] * size.height),
                    to = Offset(numbers[2] * size.width, numbers[3] * size.height),
                    colors = colors,
                    colorStops = offsets,
                )
            }
        }
        "radial" -> {
            if (parts.size < 4) return null
            val numbers = parts.slice(1..3).map { it.toFloatOrNull() ?: return null }
            gradient(parts.drop(4), theme) { size, colors, offsets ->
                RadialGradientShader(
                    center = Offset(numbers[0] * size.width, numbers[1] * size.height),
                    // Android refuses a radius of 0.
                    radius = maxOf(numbers[2] * maxOf(size.width, size.height), 0.5f),
                    colors = colors,
                    colorStops = offsets,
                )
            }
        }
        else -> null
    }
}

private fun gradient(
    stops: List<String>,
    theme: ColorScheme,
    shader: (size: Size, colors: List<Color>, offsets: List<Float>) -> Shader,
): Brush? {
    if (stops.size < 4 || stops.size % 2 != 0) {
        return null
    }

    val colors = stops.filterIndexed { index, _ -> index % 2 == 0 }.map { theme.parseColor(it) ?: return null }
    val offsets = stops.filterIndexed { index, _ -> index % 2 == 1 }.map { it.toFloatOrNull() ?: return null }
    return object : ShaderBrush() {
        override fun createShader(size: Size): Shader = shader(size, colors, offsets)
    }
}
