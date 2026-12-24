package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.test.assertRangeInfoEquals
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class IndicatorsTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View

    @Test
    fun linearProgressView_showsEachNewValue() = showsEachNewValue("ProgressView", "Linear")

    @Test
    fun circularProgressView_showsEachNewValue() = showsEachNewValue("ProgressView", "Circular")

    @Test
    fun linearGauge_showsEachNewValue() = showsEachNewValue("Gauge", "Linear")

    @Test
    fun linearCapacityGauge_showsEachNewValue() = showsEachNewValue("Gauge", "LinearCapacity")

    @Test
    fun circularGauge_showsEachNewValue() = showsEachNewValue("Gauge", "Circular")

    @Test
    fun circularCapacityGauge_showsEachNewValue() = showsEachNewValue("Gauge", "CircularCapacity")

    @Test
    fun gauge_tellsItsNameAndRange() {
        val gauge = UiNode(3, "Gauge").also {
            it.attributes += mapOf("Text" to "Heart rate", "Value" to "72", "From" to "40", "Through" to "180", "Style" to "Circular")
        }
        show(gauge)

        compose.onNodeWithContentDescription("Heart rate").assertRangeInfoEquals(ProgressBarRangeInfo(72f, 40f..180f))
        compose.runOnIdle { gauge.attributes["Value"] = "200" }

        compose.onNodeWithContentDescription("Heart rate").assertRangeInfoEquals(ProgressBarRangeInfo(180f, 40f..180f))
    }

    private fun showsEachNewValue(type: String, style: String) {
        val indicator = UiNode(3, type).also {
            it.attributes["Style"] = style
            it.attributes["Value"] = "0.1"
        }
        show(indicator)

        val atFirst = coloredPixels()
        compose.runOnIdle { indicator.attributes["Value"] = "0.9" }

        val later = coloredPixels()
        assertTrue("$later pixels are filled, before it were $atFirst", later > atFirst * 2)
    }

    private fun show(content: UiNode) {
        val page = UiNode(2, "Page").also { it.children.add(content) }
        val root = UiNode(0, "#root").also { it.children.add(UiNode(1, "NavigationStack").also { stack -> stack.children.add(page) }) }
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
        }
    }

    // Of Material's primary color, which is light, on a dark screen.
    private fun coloredPixels(): Int = compose.runOnIdle {
        val bitmap = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        view.draw(Canvas(bitmap))
        val pixels = IntArray(bitmap.width * bitmap.height)
        bitmap.getPixels(pixels, 0, bitmap.width, 0, 0, bitmap.width, bitmap.height)
        pixels.count { it == PRIMARY }
    }

    private companion object {
        const val PRIMARY = 0xFFE9DDFF.toInt()
    }
}
