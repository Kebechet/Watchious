package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.BiasAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.Text

// The native view of the golden files (GoldenNativeView.cs). The tests of one Android version share the host's classes.
internal fun registerMeter() {
    if (WatchiousNativeViews["Meter"] == null) {
        WatchiousNativeViews.register("Meter") { Meter(it) }
    }
}

@Composable
private fun Meter(view: WatchiousNativeView) {
    val level = view.attribute("Level")?.toFloatOrNull() ?: 0f
    val bar = Modifier.fillMaxWidth().height(if (view.isFullScreen) 64.dp else 8.dp)
    val screen = if (view.isFullScreen) Modifier.fillMaxSize().background(Color.DarkGray) else Modifier
    Column(
        modifier = Modifier.alpha(if (view.isEnabled) 1f else 0.4f).clickable { view.dispatch("changed", "1") }.then(screen),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        view.attribute("Text")?.let { Text(it, fontWeight = if (view.attribute("IsBold") == "true") FontWeight.Bold else null) }
        Box(bar.background(Color.Gray)) {
            Box(Modifier.fillMaxWidth(level).fillMaxHeight().background(view.color("BarColor") ?: Color.Green))
            view.parts.filter { it.name == "Mark" }.forEach { mark ->
                key(mark.id) {
                    val place = BiasAlignment((mark.attribute("Position")?.toFloatOrNull() ?: 0f) * 2 - 1, 0f)
                    val color = mark.color("MarkColor") ?: Color.White
                    Box(Modifier.align(place).width(6.dp).fillMaxHeight().background(color).testTag("mark").clickable { mark.dispatch("chosen", "1") })
                }
            }
        }
    }
}
