package com.kebechet.watchious.host

import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.pointer.PointerEvent
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.PointerInputChange
import androidx.compose.ui.node.ModifierNodeElement
import androidx.compose.ui.node.PointerInputModifierNode
import androidx.compose.ui.platform.InspectorInfo
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.dp

// What every control has in C# (View.cs), in RenderNode's modifier for it, from the outside in: the margin, how it is drawn away from
// its place (transform) and what it repeats (repeatingAnimation), the size, what TalkBack says (accessibility), its gestures, what hides
// it on the dimmed screen, the opacity, the background and what stands for it while the page loads. A container puts its padding inside of that (containerPadding).

// Whether the control and the ones around it are enabled.
internal val LocalIsEnabled = compositionLocalOf { true }

// Wear's own opacity for what is disabled, for the controls that have no disabled look of their own.
internal const val DISABLED_ALPHA = 0.38f

@Composable
internal fun UiNode.viewModifier(dispatch: EventDispatch): Modifier {
    val background = if (drawsOwnBackground()) Modifier else drawnBackground("Animation")
    val opacity = rememberMove(attribute("Opacity")?.toFloatOrNull() ?: 1f, motion("Opacity"), ::between)
    return Modifier
        .thickness(this, "Margin")
        .then(transform())
        .then(repeatingAnimation())
        .requestedSize(this)
        .then(if (isPlaceholder()) Modifier else Modifier.gestureActions(this, dispatch))
        .accessibility(this, LocalIsSilent.current)
        .rowActions(this)
        .then(if (attribute("InputTransparent") == "true" || isPlaceholder()) Modifier.inputTransparent() else Modifier)
        .gestures(this, dispatch)
        .hiddenWhileAmbient(this)
        .then(if (opacity.to != 1f || opacity.isAnimated) Modifier.graphicsLayer(opacity) else Modifier)
        .then(background)
        .wholePlaceholder(this)
        .scrollTarget(this)
}

// These have a shape of their own, which their Background fills.
private val OWN_SHAPES = setOf("Button", "IconButton", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "NavigationLink", "Card", "Slider")

private fun UiNode.drawsOwnBackground(): Boolean = type in OWN_SHAPES || isPickerRow()

internal fun UiNode.isInvisible(): Boolean = attribute("IsVisible") == "false"

internal fun UiNode.dimension(name: String): Dp? = attribute(name)?.toFloatOrNull()?.dp

// Can be read on the Background; null without one.
@Composable
internal fun UiNode.textColor(): Color? = animated(attribute("TextColor")?.let { parseContentColor(it) })

private fun Modifier.graphicsLayer(opacity: Move<Float>): Modifier = graphicsLayer {
    alpha = opacity.value.coerceIn(0f, 1f)
    clip = true
}

internal fun Modifier.containerPadding(node: UiNode): Modifier = thickness(node, "Padding")

// "left top right bottom", mirrored like the rest of the layout where text runs from right to left.
private fun Modifier.thickness(node: UiNode, name: String): Modifier {
    val sides = node.attribute(name)?.split(' ')?.mapNotNull { it.toFloatOrNull()?.dp } ?: return this
    if (sides.size != 4) {
        reportUnknownValue(node.attribute(name), name, node.type)
        return this
    }
    return padding(start = sides[0], top = sides[1], end = sides[2], bottom = sides[3])
}

// Each within the space there is. A minimum wins over a smaller size, as in MAUI.
private fun Modifier.requestedSize(node: UiNode): Modifier {
    val width = node.dimension("WidthRequest")
    val height = node.dimension("HeightRequest")
    val minimumWidth = node.dimension("MinimumWidthRequest")
    val minimumHeight = node.dimension("MinimumHeightRequest")
    return this
        .then(if (minimumWidth != null) Modifier.widthIn(min = minimumWidth) else Modifier)
        .then(if (minimumHeight != null) Modifier.heightIn(min = minimumHeight) else Modifier)
        .then(if (width != null) Modifier.width(width) else Modifier)
        .then(if (height != null) Modifier.height(height) else Modifier)
}

// Compose always gives a touch to the controls under the finger. These see it as already used, and what is around or behind them
// sees it as it was.
internal fun Modifier.inputTransparent(): Modifier = then(InputTransparentElement)

private object InputTransparentElement : ModifierNodeElement<InputTransparentNode>() {
    override fun create() = InputTransparentNode()

    override fun update(node: InputTransparentNode) {}

    override fun InspectorInfo.inspectableProperties() {
        name = "inputTransparent"
    }

    override fun equals(other: Any?): Boolean = other === this

    override fun hashCode(): Int = 0
}

private class InputTransparentNode : Modifier.Node(), PointerInputModifierNode {
    private var hidden = emptyList<PointerInputChange>()

    override fun onPointerEvent(pointerEvent: PointerEvent, pass: PointerEventPass, bounds: IntSize) {
        when (pass) {
            PointerEventPass.Initial -> {
                hidden = pointerEvent.changes.filterNot { it.isConsumed }
                hidden.forEach { it.consume() }
            }
            PointerEventPass.Main -> {
                @Suppress("DEPRECATION")
                hidden.forEach {
                    it.consumed.downChange = false
                    it.consumed.positionChange = false
                }
                hidden = emptyList()
            }
            PointerEventPass.Final -> {}
        }
    }

    override fun onCancelPointerInput() {
        hidden = emptyList()
    }

    override fun sharePointerInputWithSiblings(): Boolean = true
}
