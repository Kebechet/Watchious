package com.kebechet.watchious.samples.nativeviews

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.unit.dp
import com.kebechet.watchious.host.WatchiousNativeView
import kotlin.math.roundToInt

// Each value is drawn at its index. A tap selects the nearest one.
@Composable
internal fun LineChart(view: WatchiousNativeView) {
    val values = view.attribute("Values").orEmpty().split(' ').mapNotNull { it.toFloatOrNull() }
    val selected = view.attribute("SelectedIndex")?.toIntOrNull()?.let { index -> index.takeIf { it in values.indices } }
    val color = view.color("LineColor") ?: Color.Green
    val lineWidth = if (view.isAmbient) 1.dp else 3.dp
    val touch = Modifier.pointerInput(values.size) {
        detectTapGestures { position ->
            if (values.isNotEmpty()) {
                val index = (position.x / size.width * values.lastIndex).roundToInt()
                view.dispatch("selected", index.coerceIn(values.indices).toString())
            }
        }
    }

    Canvas(Modifier.fillMaxSize().then(touch)) {
        if (values.size < 2) {
            return@Canvas
        }

        val room = 6.dp.toPx()
        val range = (values.max() - values.min()).coerceAtLeast(1f)
        val points = values.mapIndexed { index, value ->
            Offset(
                x = room + (size.width - 2 * room) * index / values.lastIndex,
                y = room + (size.height - 2 * room) * (values.max() - value) / range,
            )
        }
        val line = Path().apply {
            moveTo(points[0].x, points[0].y)
            points.drop(1).forEach { lineTo(it.x, it.y) }
        }
        drawPath(line, color, style = Stroke(lineWidth.toPx()))
        selected?.let { drawCircle(color, radius = room, center = points[it]) }
    }
}
