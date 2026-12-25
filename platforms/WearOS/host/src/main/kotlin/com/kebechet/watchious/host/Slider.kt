package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.IntrinsicMeasurable
import androidx.compose.ui.layout.IntrinsicMeasureScope
import androidx.compose.ui.layout.LayoutModifier
import androidx.compose.ui.layout.Measurable
import androidx.compose.ui.layout.MeasureResult
import androidx.compose.ui.layout.MeasureScope
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.Slider
import androidx.wear.compose.material3.SliderDefaults
import kotlin.math.sign

private val NAMES = RangeNames("Minimum", "Maximum", "Step")

// Material's slider, which only its buttons change; the crown is added here. It gets the value as the number of steps, as a Float
// can't hold every value exactly.
@Composable
internal fun WatchSlider(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val value = rememberSteppedValue(node, NAMES, dispatch)
    val level = LocalScreenLevel.current
    val background = node.background()
    val colors = SliderDefaults.sliderColors()
    // Of a range without a step in it, too.
    val stepCount = value.stepCount.coerceAtLeast(1)
    Slider(
        value = value.position.toFloat(),
        onValueChange = { value.change((it - value.position).sign.toInt(), hasHaptics = false) },
        steps = stepCount - 1,
        modifier = modifier
            .stepped(value) { level?.show(value) }
            .then(SliderSize)
            .then(if (background != null) Modifier.background(background, SliderDefaults.shape) else Modifier)
            .ambientOutline(SliderDefaults.shape),
        enabled = LocalIsEnabled.current && value.maximum > value.minimum,
        valueRange = 0f..stepCount.toFloat(),
        colors = if (background == null) colors else SliderDefaults.sliderColors(
            containerColor = Color.Transparent,
            disabledContainerColor = Color.Transparent,
        ),
    )
}

// In the middle of a larger height. And what is around it can ask for its size, which Compose can't tell for Material's slider, as it
// composes its content only when it is measured.
private object SliderSize : LayoutModifier {
    private val HEIGHT = 52.dp
    private val LEAST_WIDTH = 120.dp

    override fun MeasureScope.measure(measurable: Measurable, constraints: Constraints): MeasureResult {
        val placeable = measurable.measure(constraints.copy(minHeight = 0))
        val height = constraints.constrainHeight(placeable.height)
        return layout(placeable.width, height) { placeable.place(0, (height - placeable.height) / 2) }
    }

    override fun IntrinsicMeasureScope.minIntrinsicWidth(measurable: IntrinsicMeasurable, height: Int): Int = LEAST_WIDTH.roundToPx()

    override fun IntrinsicMeasureScope.maxIntrinsicWidth(measurable: IntrinsicMeasurable, height: Int): Int = LEAST_WIDTH.roundToPx()

    override fun IntrinsicMeasureScope.minIntrinsicHeight(measurable: IntrinsicMeasurable, width: Int): Int = HEIGHT.roundToPx()

    override fun IntrinsicMeasureScope.maxIntrinsicHeight(measurable: IntrinsicMeasurable, width: Int): Int = HEIGHT.roundToPx()
}
