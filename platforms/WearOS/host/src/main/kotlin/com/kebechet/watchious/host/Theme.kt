package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.remember
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.core.graphics.ColorUtils
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.dynamicColorScheme

// The app's theme (ITheme), whose colors the NavigationStack has, as Material's color scheme.
@Composable
internal fun appColorScheme(root: UiNode): ColorScheme {
    val stack = root.children.firstOrNull { it.type == "NavigationStack" }
    val context = LocalContext.current
    // The watch face's colors are resources, which change with the configuration. Null before Wear OS 6, or without colors of a watch face.
    // Its background is a dark gray, but a page without a background of its own is black, as on the always-on screen.
    val dynamic = if (stack?.attribute("UseDynamicColor") == "true") {
        remember(context, LocalConfiguration.current) { dynamicColorScheme(context)?.copy(background = Color.Black) }
    } else {
        null
    }
    val colors = listOf("Primary", "OnPrimary", "Surface", "OnSurface", "Error", "OnError").map { stack?.themeColor(it) }
    val isAmbient = LocalIsAmbient.current
    return remember(dynamic, colors, isAmbient) {
        val scheme = dynamic ?: colorScheme(colors)
        if (isAmbient) scheme.dimmed() else scheme
    }
}

private fun UiNode.themeColor(name: String): Color? {
    val value = attribute(name) ?: return null
    return parseHexColor(value) ?: run {
        reportUnknownValue(value, name, type)
        null
    }
}

private fun colorScheme(colors: List<Color?>): ColorScheme {
    val (primary, onPrimary, surface, onSurface, error) = colors
    val onError = colors.last()
    var scheme = ColorScheme()
    if (primary != null) {
        scheme = scheme.copy(
            primary = primary,
            primaryDim = primary.withTone { it - 10 },
            primaryContainer = primary.withTone(::containerTone),
            onPrimaryContainer = primary.withTone { 95f },
        )
    }
    if (surface != null) {
        scheme = scheme.copy(
            surfaceContainerLow = surface.withTone { it - 5 },
            surfaceContainer = surface,
            surfaceContainerHigh = surface.withTone { it + 10 },
        )
    }
    if (onSurface != null) {
        scheme = scheme.copy(onSurface = onSurface, onSurfaceVariant = onSurface.copy(alpha = 0.75f))
    }
    if (error != null) {
        scheme = scheme.copy(
            error = error,
            errorDim = error.withTone { it - 10 },
            errorContainer = error.withTone(::containerTone),
            onErrorContainer = error.withTone { 95f },
        )
    }
    return scheme.copy(onPrimary = onPrimary ?: scheme.onPrimary, onError = onError ?: scheme.onError)
}

// Material's own containers have a tone of 30 behind a color of 90. A dark color needs a darker one, to stand out from it.
private fun containerTone(tone: Float): Float = minOf(30f, tone / 2)

// The same hue in another tone, from 0 (black) to 100 (white), as Material makes its own palettes.
internal fun Color.withTone(change: (Float) -> Float): Color {
    val hueChromaTone = FloatArray(3)
    ColorUtils.colorToM3HCT(toArgb(), hueChromaTone)
    val tone = change(hueChromaTone[2]).coerceIn(0f, 100f)
    return Color(ColorUtils.M3HCTToColor(hueChromaTone[0], hueChromaTone[1], tone)).copy(alpha = alpha)
}

// A color as C# sends it (Color.ToProtocol): #RRGGBBAA, or the name of one of the theme's (ThemeColors).
@Composable
@ReadOnlyComposable
internal fun parseColor(value: String): Color? = MaterialTheme.colorScheme.parseColor(value)

// Of a text or an icon.
@Composable
@ReadOnlyComposable
internal fun parseContentColor(value: String): Color? {
    val color = parseColor(value)
    return if (LocalIsAmbient.current) color?.dimmedContent(MaterialTheme.colorScheme) else color
}

internal fun ColorScheme.parseColor(value: String): Color? = when (value) {
    "Primary" -> primary
    "OnPrimary" -> onPrimary
    "Surface" -> surfaceContainer
    "OnSurface" -> onSurface
    "Error" -> error
    "OnError" -> onError
    else -> parseHexColor(value)
}

private fun parseHexColor(hex: String): Color? {
    if (hex.length != 9 || hex[0] != '#') {
        return null
    }

    val value = hex.substring(1).toLongOrNull(16) ?: return null
    return Color(
        red = ((value shr 24) and 0xFF) / 255f,
        green = ((value shr 16) and 0xFF) / 255f,
        blue = ((value shr 8) and 0xFF) / 255f,
        alpha = (value and 0xFF) / 255f,
    )
}
