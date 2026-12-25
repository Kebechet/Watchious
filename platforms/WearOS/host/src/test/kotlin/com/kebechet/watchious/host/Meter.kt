package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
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
    Column(
        modifier = Modifier.alpha(if (view.isEnabled) 1f else 0.4f).clickable { view.dispatch("changed", "1") },
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        view.attribute("Text")?.let { Text(it, fontWeight = if (view.attribute("IsBold") == "true") FontWeight.Bold else null) }
        Box(Modifier.fillMaxWidth().height(8.dp).background(Color.Gray)) {
            Box(Modifier.fillMaxWidth(level).height(8.dp).background(view.color("BarColor") ?: Color.Green))
        }
    }
}
