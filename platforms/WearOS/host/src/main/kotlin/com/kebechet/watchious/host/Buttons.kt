package com.kebechet.watchious.host

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.drawOutline
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.graphics.painter.BrushPainter
import androidx.compose.ui.text.style.TextAlign
import androidx.wear.compose.material3.Button
import androidx.wear.compose.material3.ButtonColors
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.CompactButton
import androidx.wear.compose.material3.CompactButtonDefaults
import androidx.wear.compose.material3.IconButton
import androidx.wear.compose.material3.IconButtonColors
import androidx.wear.compose.material3.IconButtonDefaults
import androidx.wear.compose.material3.LocalTextConfiguration
import androidx.wear.compose.material3.LocalTextStyle
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.touchTargetAwareSize

// A Button and an IconButton (Button.cs, IconButton.cs): which of Material's buttons they are follows from their Style, Role and Size.

private enum class ButtonLook { FILLED, TONAL, OUTLINED, PLAIN }

@Composable
internal fun WatchButton(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val onClick = { node.dispatch("click", null, dispatch) }
    val isEnabled = LocalIsEnabled.current
    val background = node.background()
    val look = node.buttonLook(automatic = if (node.attribute("Role") == "Cancel") ButtonLook.OUTLINED else ButtonLook.FILLED)
    val colors = node.buttonColors(look, background)
    val border = node.buttonBorder(look, background)
    val text = node.attribute("Text").orEmpty()
    val secondaryText = node.attribute("SecondaryText").orEmpty()
    val isIconOnly = node.hasIcon() && text.isEmpty() && secondaryText.isEmpty()
    val spokenIcon = if (isIconOnly && node.spokenText() == null) node.iconName() else null
    if (node.isCompact()) {
        val shape = CompactButtonDefaults.shape
        CompactButton(
            onClick = onClick,
            modifier = if (background == null) modifier else modifier.compactBackground(background, shape, isEnabled),
            icon = if (!node.hasIcon()) null else ({
                WatchIcon(node, if (isIconOnly) CompactButtonDefaults.SmallIconSize else CompactButtonDefaults.ExtraSmallIconSize, Modifier, spokenIcon)
            }),
            enabled = isEnabled,
            shape = shape,
            colors = colors,
            border = border,
            label = if (isIconOnly) null else ({ ButtonText(node, text, if (node.keepsCompactWidth()) Modifier else Modifier.fillMaxWidth(), hasTextOnly = !node.hasIcon()) }),
        )
        return
    }

    val hasTextOnly = !node.hasIcon() && secondaryText.isEmpty()
    val icon: (@Composable BoxScope.() -> Unit)? = if (!node.hasIcon() || isIconOnly) null else ({ WatchIcon(node, ButtonDefaults.IconSize) })
    val secondaryLabel: (@Composable RowScope.() -> Unit)? = if (secondaryText.isEmpty()) null else ({ WatchText(secondaryText, Modifier.silentIfSpoken(node), textAlign = startOfLayout) })
    val label: @Composable RowScope.() -> Unit = {
        if (isIconOnly) {
            Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) { WatchIcon(node, ButtonDefaults.IconSize, Modifier, spokenIcon) }
        } else {
            ButtonText(node, text, Modifier.fillMaxWidth(), hasTextOnly)
        }
    }
    if (background == null) {
        Button(
            onClick = onClick,
            modifier = modifier,
            secondaryLabel = secondaryLabel,
            icon = icon,
            enabled = isEnabled,
            colors = colors,
            border = border,
            label = label,
        )
    } else {
        Button(
            onClick = onClick,
            containerPainter = remember(background) { BrushPainter(background) },
            modifier = modifier,
            secondaryLabel = secondaryLabel,
            icon = icon,
            enabled = isEnabled,
            colors = colors,
            label = label,
        )
    }
}

// Next to an icon or above a second text it starts at the same place on each line, as Material wants it.
@Composable
private fun ButtonText(node: UiNode, text: String, modifier: Modifier, hasTextOnly: Boolean) {
    WatchText(
        text = text,
        modifier = modifier.silentIfSpoken(node),
        style = node.textStyle(LocalTextStyle.current),
        textAlign = if (hasTextOnly) TextAlign.Center else startOfLayout,
        maxLines = node.maxLines() ?: LocalTextConfiguration.current.maxLines,
        overflow = node.textOverflow(),
        canBeCut = node.maxLines() != null,
    )
}

@Composable
internal fun WatchIconButton(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val isEnabled = LocalIsEnabled.current
    val background = node.background()
    // Material's own ✕ is tonal too, so a Cancel is like any other.
    val look = node.buttonLook(automatic = ButtonLook.TONAL)
    val requestedSide = listOfNotNull(node.dimension("WidthRequest"), node.dimension("HeightRequest")).minOrNull()
    val side = requestedSide ?: if (node.isCompact()) IconButtonDefaults.ExtraSmallButtonSize else IconButtonDefaults.DefaultButtonSize
    IconButton(
        onClick = { node.dispatch("click", null, dispatch) },
        // A size of its own is the button's, without Material's space for the finger around a small one.
        modifier = modifier.then(if (requestedSide == null) Modifier.touchTargetAwareSize(side) else Modifier.size(side)).then(
            if (background == null) Modifier else Modifier.background(background, CircleShape, alpha = if (isEnabled) 1f else ButtonDefaults.DisabledContainerAlpha),
        ),
        enabled = isEnabled,
        colors = node.iconButtonColors(look, background),
        border = node.buttonBorder(look, background),
    ) {
        WatchIcon(node, IconButtonDefaults.iconSizeFor(side), Modifier, if (node.spokenText() == null) node.iconName() else null)
    }
}

internal fun UiNode.isCompact(): Boolean = when (val size = attribute("Size")) {
    "Compact" -> true
    null -> false
    else -> {
        reportUnknownValue(size, "Size", type)
        false
    }
}

// Material's compact button is as wide as its content, also in a column, unless the page wants it to fill that.
internal fun UiNode.keepsCompactWidth(): Boolean = isCompact() && horizontalOptions() != LayoutOption.FILL

// On the dimmed screen one that has a container has a line around it instead.
@Composable
private fun UiNode.buttonLook(automatic: ButtonLook): ButtonLook {
    val look = when (val style = attribute("Style")) {
        "Filled" -> ButtonLook.FILLED
        "Tonal" -> ButtonLook.TONAL
        "Outlined" -> ButtonLook.OUTLINED
        "Plain" -> ButtonLook.PLAIN
        "Automatic", null -> automatic
        else -> {
            reportUnknownValue(style, "Style", type)
            automatic
        }
    }
    val hasContainer = look != ButtonLook.PLAIN || attribute("Background") != null
    return if (LocalIsAmbient.current && hasContainer) ButtonLook.OUTLINED else look
}

private fun UiNode.isDestructive(): Boolean = when (val role = attribute("Role")) {
    "Destructive" -> true
    "Cancel", null -> false
    else -> {
        reportUnknownValue(role, "Role", type)
        false
    }
}

// Unspecified is Material's own for the look.
private class RoleColors(val container: Color, val content: Color)

@Composable
private fun UiNode.roleColors(look: ButtonLook): RoleColors {
    val scheme = MaterialTheme.colorScheme
    val textColor = textColor()
    val (container, content) = when {
        !isDestructive() -> Color.Unspecified to Color.Unspecified
        look == ButtonLook.FILLED -> scheme.error to scheme.onError
        look == ButtonLook.TONAL -> scheme.errorContainer to scheme.onErrorContainer
        else -> Color.Unspecified to scheme.error
    }
    return RoleColors(container, textColor ?: content)
}

@Composable
private fun UiNode.buttonColors(look: ButtonLook, background: Brush?): ButtonColors {
    val role = roleColors(look)
    val content = role.content
    val secondary = content.secondary()
    return when {
        background != null -> ButtonDefaults.buttonWithContainerPainterColors(content, secondary, content)
        look == ButtonLook.FILLED -> ButtonDefaults.buttonColors(role.container, content, secondary, content)
        look == ButtonLook.TONAL -> ButtonDefaults.filledTonalButtonColors(role.container, content, secondary, content)
        look == ButtonLook.OUTLINED -> ButtonDefaults.outlinedButtonColors(content, secondary, content)
        else -> ButtonDefaults.childButtonColors(content, secondary, content)
    }
}

@Composable
private fun UiNode.iconButtonColors(look: ButtonLook, background: Brush?): IconButtonColors {
    val role = roleColors(look)
    return when {
        background != null || look == ButtonLook.PLAIN -> IconButtonDefaults.iconButtonColors(contentColor = role.content)
        look == ButtonLook.FILLED -> IconButtonDefaults.filledIconButtonColors(role.container, role.content)
        look == ButtonLook.TONAL -> IconButtonDefaults.filledTonalIconButtonColors(role.container, role.content)
        else -> IconButtonDefaults.outlinedIconButtonColors(role.content)
    }
}

@Composable
private fun UiNode.buttonBorder(look: ButtonLook, background: Brush?): BorderStroke? {
    if (look != ButtonLook.OUTLINED || background != null) {
        return null
    }
    val isEnabled = LocalIsEnabled.current
    return if (isDestructive()) {
        ButtonDefaults.outlinedButtonBorder(isEnabled, borderColor = MaterialTheme.colorScheme.error)
    } else {
        ButtonDefaults.outlinedButtonBorder(isEnabled)
    }
}

// CompactButton takes no painter for its container, which is lower than its place, with space for the finger above and below it.
@Composable
private fun Modifier.compactBackground(brush: Brush, shape: Shape, isEnabled: Boolean): Modifier {
    val alpha = if (isEnabled) 1f else ButtonDefaults.DisabledContainerAlpha
    return drawWithCache {
        val top = CompactButtonDefaults.TapTargetPadding.calculateTopPadding().toPx()
        val container = Size(size.width, size.height - top - CompactButtonDefaults.TapTargetPadding.calculateBottomPadding().toPx())
        val outline = shape.createOutline(container, layoutDirection, this)
        onDrawBehind { translate(top = top) { drawOutline(outline, brush, alpha) } }
    }
}
