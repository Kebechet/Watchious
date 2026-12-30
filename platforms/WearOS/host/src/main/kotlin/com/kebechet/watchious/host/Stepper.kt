package com.kebechet.watchious.host

import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.movableContentOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.wear.compose.material3.IconButton
import androidx.wear.compose.material3.IconButtonDefaults
import androidx.wear.compose.material3.LevelIndicator
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.SliderDefaults
import androidx.wear.compose.material3.Stepper
import androidx.wear.compose.material3.StepperColors
import androidx.wear.compose.material3.StepperDefaults
import kotlinx.coroutines.delay
import kotlin.math.sign

private val NAMES = RangeNames("Minimum", "Maximum", "Increment")

// Material's stepper fills the screen, so it is only for a page that has nothing else (UiNode.onlyStepper). Between other controls its
// two buttons are at both sides of the value instead of above and below it.
@Composable
internal fun WatchStepper(node: UiNode, dispatch: EventDispatch, modifier: Modifier, parent: LayoutParent) {
    val value = rememberSteppedValue(node, NAMES, dispatch)
    val isNamed = node.spokenText() != null
    val content: @Composable (TextStyle) -> Unit = { style ->
        CompositionLocalProvider(LocalIsSilent provides (LocalIsSilent.current || isNamed)) {
            if (node.children.any { !it.takesNoPlace() }) {
                VStackLayout(node.children, 0.dp, dispatch, Modifier)
            } else {
                ValueText(node, value, style)
            }
        }
    }
    val colors = StepperDefaults.colors()
    if (parent == LayoutParent.SCREEN) {
        FullScreenStepper(value, colors, modifier) { content(MaterialTheme.typography.numeralLarge) }
        return
    }

    val level = LocalScreenLevel.current
    Row(
        modifier = modifier.stepped(value) { level?.show(value) }.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        StepButton(canStep = value.value > value.minimum, colors, onStep = { value.change(-1) }) { SliderDefaults.DecreaseIcon() }
        Box(Modifier.weight(1f), contentAlignment = Alignment.Center) { content(MaterialTheme.typography.numeralSmall) }
        StepButton(canStep = value.value < value.maximum, colors, onStep = { value.change(1) }) { SliderDefaults.IncreaseIcon() }
    }
}

@Composable
private fun FullScreenStepper(value: SteppedValue, colors: StepperColors, modifier: Modifier, content: @Composable () -> Unit) {
    val stepCount = value.stepCount.coerceAtLeast(1)
    val isEnabled = LocalIsEnabled.current
    val currentContent by rememberUpdatedState(content)
    val shownContent = remember { movableContentOf { currentContent() } }
    Box(modifier.fillMaxSize().stepped(value), contentAlignment = Alignment.Center) {
        if (LocalIsAmbient.current) {
            // Material's has its upper button where the time is, and so hides the time. The dimmed screen shows it, and no buttons.
            shownContent()
        } else {
            Stepper(
                value = value.position.toFloat(),
                onValueChange = { value.change((it - value.position).sign.toInt(), hasHaptics = false) },
                steps = stepCount - 1,
                decreaseIcon = { SliderDefaults.DecreaseIcon() },
                increaseIcon = { SliderDefaults.IncreaseIcon() },
                enabled = isEnabled && value.maximum > value.minimum,
                valueRange = 0f..stepCount.toFloat(),
                colors = colors,
            ) {
                shownContent()
            }
        }
        LevelIndicator({ value.fraction }, Modifier.align(Alignment.CenterStart), enabled = isEnabled)
    }
}

// The Stepper of a page that has nothing else, not even on the screen's edges.
internal fun UiNode.onlyStepper(edges: ScreenEdges): UiNode? = children.filterNot { it.takesNoPlace() }.singleOrNull()
    ?.takeIf { it.type == "Stepper" && edges.isEmpty && edges.toolbar.items.isEmpty() && it.attributes.keys.none { name -> name in PLACING } }

private val PLACING = setOf(
    "HorizontalOptions", "VerticalOptions", "Margin", "WidthRequest", "HeightRequest", "MinimumWidthRequest", "MinimumHeightRequest", "Background",
)

// As large as fits. TalkBack says it for the Stepper itself.
@Composable
private fun ValueText(node: UiNode, value: SteppedValue, style: TextStyle) {
    val color = node.textColor() ?: LocalContentColor.current
    BasicText(
        text = numberText(value.value),
        modifier = Modifier.clearAndSetSemantics {},
        style = style.copy(textAlign = TextAlign.Center),
        color = { color },
        overflow = TextOverflow.Ellipsis,
        maxLines = 1,
        autoSize = TextAutoSize.StepBased(minFontSize = 10.sp, maxFontSize = style.fontSize, stepSize = 0.5.sp),
    )
}

// Goes on while it is held, as Material's.
@Composable
private fun StepButton(canStep: Boolean, colors: StepperColors, onStep: () -> Unit, icon: @Composable () -> Unit) {
    val interactions = remember { MutableInteractionSource() }
    val isPressed by interactions.collectIsPressedAsState()
    val step by rememberUpdatedState(onStep)
    var isRepeating by remember { mutableStateOf(false) }
    LaunchedEffect(isPressed) {
        isRepeating = false
        if (isPressed) {
            delay(HOLD_MILLIS)
            isRepeating = true
            while (true) {
                step()
                delay(REPEAT_MILLIS)
            }
        }
    }
    IconButton(
        onClick = { if (!isRepeating) step() },
        modifier = Modifier.size(48.dp),
        enabled = LocalIsEnabled.current && canStep,
        colors = IconButtonDefaults.iconButtonColors(
            containerColor = colors.buttonContainerColor,
            contentColor = colors.buttonIconColor,
            disabledContainerColor = colors.disabledButtonContainerColor,
            disabledContentColor = colors.disabledButtonIconColor,
        ),
        border = ambientBorder(LocalIsEnabled.current && canStep),
        interactionSource = interactions,
    ) {
        icon()
    }
}

private const val HOLD_MILLIS = 500L
private const val REPEAT_MILLIS = 60L
