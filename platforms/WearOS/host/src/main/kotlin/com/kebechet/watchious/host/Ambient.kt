package com.kebechet.watchious.host

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.CircularProgressIndicator
import androidx.wear.compose.material3.CircularProgressIndicatorDefaults
import androidx.wear.compose.material3.ColorScheme
import androidx.wear.compose.material3.LinearProgressIndicator
import androidx.wear.compose.material3.LinearProgressIndicatorDefaults
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.ProgressIndicatorDefaults

// The dimmed always-on screen, most of which has to stay black (https://developer.android.com/training/wearables/always-on): every control
// stays where it is, with a line around it instead of a filled shape, dimmed texts and pictures, and nothing that moves. Material's
// controls have no look for it. Most of them get it from their colors (ColorScheme.dimmed) and a border.

// Whether the watch shows that screen, which C#'s WearOSAmbientMode reports (WatchiousComposeHost.setAmbient).
internal val LocalIsAmbient = compositionLocalOf { false }

internal const val DIMMED_PICTURE_ALPHA = 0.5f

internal val THIN_STROKE = 2.dp

// From 0 (black) to 100 (white).
private const val BRIGHTEST_TONE = 80f
private const val BRIGHTEST_SECONDARY_TONE = 65f
private const val DARKEST_TONE = 50f
private const val BLOCK_TONE = 25f

// A relative luminance, that of DARKEST_TONE. A darker text, such as a black one on a yellow button, can't be read on black.
private const val DARKEST_CONTENT = 0.18f

internal fun Color.dimmed(brightest: Float = BRIGHTEST_TONE): Color = withTone { it.coerceIn(DARKEST_TONE, brightest) }

internal fun ColorScheme.dimmed(): ColorScheme = copy(
    primary = primary.dimmed(),
    primaryDim = primaryDim.dimmed(),
    primaryContainer = Color.Black,
    onPrimaryContainer = onPrimaryContainer.dimmed(),
    secondary = secondary.dimmed(),
    secondaryDim = secondaryDim.dimmed(),
    secondaryContainer = Color.Black,
    onSecondaryContainer = onSecondaryContainer.dimmed(),
    tertiary = tertiary.dimmed(),
    tertiaryDim = tertiaryDim.dimmed(),
    tertiaryContainer = Color.Black,
    onTertiaryContainer = onTertiaryContainer.dimmed(),
    surfaceContainerLow = Color.Black,
    surfaceContainer = Color.Black,
    surfaceContainerHigh = Color.Black,
    onSurface = onSurface.dimmed(),
    onSurfaceVariant = onSurfaceVariant.dimmed(BRIGHTEST_SECONDARY_TONE),
    outline = outline.dimmed(BRIGHTEST_SECONDARY_TONE),
    onBackground = onBackground.dimmed(),
    error = error.dimmed(),
    errorDim = errorDim.dimmed(),
    errorContainer = Color.Black,
    onErrorContainer = onErrorContainer.dimmed(),
)

// Of a text or an icon, which stands on black there, whatever is behind it on the lit screen.
internal fun Color.dimmedContent(scheme: ColorScheme): Color = if (luminance() < DARKEST_CONTENT) scheme.onSurface else dimmed()

// For a control that is filled while the screen is lit, and has a border of its own.
@Composable
internal fun ambientBorder(isEnabled: Boolean): BorderStroke? =
    if (LocalIsAmbient.current) ButtonDefaults.outlinedButtonBorder(isEnabled) else null

// For one that has none.
@Composable
internal fun Modifier.ambientOutline(shape: Shape): Modifier {
    val border = ambientBorder(LocalIsEnabled.current) ?: return this
    return border(border, shape)
}

// Covers all that is in the control with a dark block, as SwiftUI's privacySensitive does with a text. One for a page's whole List
// would be too large, so its place stays empty.
@Composable
internal fun Modifier.hiddenWhileAmbient(node: UiNode): Modifier {
    if (node.attribute("IsPrivate") != "true" || !LocalIsAmbient.current) {
        return this
    }
    val outline = MaterialTheme.colorScheme.outlineVariant
    val color = remember(outline) { outline.withTone { BLOCK_TONE } }
    val isEmpty = node.fillsPage()
    return drawWithContent {
        if (!isEmpty) {
            val radius = minOf(size.minDimension / 4, LARGEST_BLOCK_RADIUS.toPx())
            drawRoundRect(color, cornerRadius = CornerRadius(radius))
        }
    }
}

private val LARGEST_BLOCK_RADIUS = 12.dp

// Material's progress ring, and a thin line in the middle of its place on the dimmed screen.
@Composable
internal fun ProgressRing(
    progress: () -> Float,
    modifier: Modifier,
    strokeWidth: Dp,
    startAngle: Float = CircularProgressIndicatorDefaults.StartAngle,
    endAngle: Float = startAngle,
) {
    val isAmbient = LocalIsAmbient.current
    WithoutOwnMotion {
        CircularProgressIndicator(
            progress = progress,
            modifier = if (isAmbient) modifier.padding((strokeWidth - THIN_STROKE).coerceAtLeast(0.dp) / 2) else modifier,
            startAngle = startAngle,
            endAngle = endAngle,
            colors = if (isAmbient) ProgressIndicatorDefaults.colors(trackColor = MaterialTheme.colorScheme.outlineVariant) else ProgressIndicatorDefaults.colors(),
            strokeWidth = if (isAmbient) minOf(strokeWidth, THIN_STROKE) else strokeWidth,
        )
    }
}

// The same for its bar, which can't be that thin itself.
@Composable
internal fun ProgressBar(progress: () -> Float, modifier: Modifier) {
    if (!LocalIsAmbient.current) {
        WithoutOwnMotion { LinearProgressIndicator(progress, modifier) }
        return
    }

    val color = MaterialTheme.colorScheme.primary
    val trackColor = MaterialTheme.colorScheme.outlineVariant
    Canvas(modifier.fillMaxWidth().height(LinearProgressIndicatorDefaults.StrokeWidthLarge)) {
        drawThinLine(trackColor, 1f)
        val fraction = progress().coerceIn(0f, 1f)
        if (fraction > 0) {
            drawThinLine(color, fraction)
        }
    }
}

private fun DrawScope.drawThinLine(color: Color, fraction: Float) {
    val margin = LinearProgressIndicatorDefaults.StrokeWidthLarge.toPx() / 2
    val end = margin + (size.width - 2 * margin) * fraction
    val isMirrored = layoutDirection == LayoutDirection.Rtl
    val place = { x: Float -> Offset(if (isMirrored) size.width - x else x, size.height / 2) }
    drawLine(color, place(margin), place(end), THIN_STROKE.toPx(), StrokeCap.Round)
}
