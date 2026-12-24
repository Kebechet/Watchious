package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.junit4.createComposeRule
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
internal class ProgressViewTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View

    @Test
    fun linear_showsEachNewValue() = showsEachNewValue("Linear")

    @Test
    fun circular_showsEachNewValue() = showsEachNewValue("Circular")

    private fun showsEachNewValue(style: String) {
        val progress = UiNode(3, "ProgressView").also {
            it.attributes["Style"] = style
            it.attributes["Value"] = "0.1"
        }
        val page = UiNode(2, "Page").also { it.children.add(progress) }
        val root = UiNode(0, "#root").also { it.children.add(UiNode(1, "NavigationStack").also { stack -> stack.children.add(page) }) }
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
        }

        val atFirst = coloredPixels()
        compose.runOnIdle { progress.attributes["Value"] = "0.9" }

        val later = coloredPixels()
        assertTrue("$later pixels are filled, before it were $atFirst", later > atFirst * 2)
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
