package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.Dp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Wear.TimeText and the time that a page without one shows (https://github.com/Kebechet/Watchious/issues/106).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class TimeTextTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View
    private var lastId = 0
    private val timeText = node("Wear.TimeText")

    @Test
    fun page_showsTheTime() {
        show(node("Page", label("5 km")))

        assertTrue(isTimeShown())
    }

    @Test
    fun pageThatDoesNotScroll_canHideTheTime() = assertHides(node("Page", node("VStack", label("5 km"), timeText)))

    @Test
    fun list_canHideTheTime() = assertHides(node("Page", node("List", label("5 km")), timeText))

    @Test
    fun scrollView_canHideTheTime() = assertHides(node("Page", node("ScrollView", label("5 km")), timeText))

    @Test
    fun tab_hidesTheTimeForItself() {
        val first = node("Tab", label("5 km"), timeText.also { it.attributes["IsVisible"] = "false" })
        val tabs = node("TabView", first, node("Tab", label("142 bpm")))
        show(node("Page", tabs))
        assertFalse(isTimeShown())

        compose.runOnIdle { tabs.attributes["SelectedIndex"] = "1" }
        compose.waitForIdle()

        assertTrue(isTimeShown())
    }

    @Test
    fun textBeforeTheTime_takesNothingFromTheContent() {
        show(node("Page", node("List", label("5 km")), timeText))
        val top = top("5 km")

        compose.runOnIdle { timeText.attributes["Text"] = "Run" }
        compose.waitForIdle()

        assertTrue(isTimeShown())
        assertEquals(top, top("5 km"))
    }

    private fun assertHides(page: UiNode) {
        show(page)
        assertTrue(isTimeShown())

        compose.runOnIdle { timeText.attributes["IsVisible"] = "false" }
        compose.waitForIdle()
        assertFalse(isTimeShown())

        compose.runOnIdle { timeText.attributes.remove("IsVisible") }
        compose.waitForIdle()
        assertTrue(isTimeShown())
    }

    private fun top(text: String): Dp = compose.onNodeWithText(text).getUnclippedBoundsInRoot().top

    // Whether anything is drawn along the top edge, where the time is.
    private fun isTimeShown(): Boolean {
        val bitmap = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(bitmap)) }
        val pixels = IntArray(view.width * TIME_HEIGHT)
        bitmap.getPixels(pixels, 0, view.width, 0, 0, view.width, TIME_HEIGHT)
        return pixels.any { Color(it).luminance() > 0.5f }
    }

    private fun show(page: UiNode) {
        page.attributes["Route"] = "/"
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
        }
        compose.waitForIdle()
    }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun node(type: String, vararg children: UiNode) = UiNode(++lastId, type).also { it.children.addAll(children) }
}

private const val TIME_HEIGHT = 44
