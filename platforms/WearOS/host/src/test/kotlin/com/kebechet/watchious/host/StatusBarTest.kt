package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.core.graphics.Insets
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.wear.utils.resetWearApiVersion
import androidx.wear.utils.setWearApiVersion
import com.google.wear.settings.WearSettings
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// A watch whose system shows the time in a status bar over every app (https://github.com/Kebechet/Watchious/issues/106).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class StatusBarTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View
    private var lastId = 0
    private val timeText = node("Wear.TimeText")

    @Before
    fun turnOn() {
        WearSettings.hasStatusBar = true
        setWearApiVersion(platform = 37, incremental = 2)
    }

    @After
    fun turnOff() {
        WearSettings.hasStatusBar = false
        resetWearApiVersion()
    }

    @Test
    fun list_startsBelowTheBarAndDrawsNoTime() = assertLeavesTheTimeToTheBar(node("List", label("5 km")))

    @Test
    fun scrollView_startsBelowTheBarAndDrawsNoTime() = assertLeavesTheTimeToTheBar(node("ScrollView", label("5 km")))

    @Test
    fun pageThatDoesNotScroll_startsBelowTheBarAndDrawsNoTime() = assertLeavesTheTimeToTheBar(label("5 km"))

    @Test
    fun textBeforeTheTime_isDrawnByTheApp() {
        timeText.attributes["Text"] = "Run"
        show(node("Page", node("List", label("5 km")), timeText))

        assertTrue(isTimeDrawn())
        assertTrue(top("5 km") < BAR_HEIGHT)
    }

    @Test
    fun list_withoutTheTime_startsHigher() {
        timeText.attributes["IsVisible"] = "false"
        show(node("Page", node("List", label("5 km")), timeText))

        assertFalse(isTimeDrawn())
        assertTrue(top("5 km") < BAR_HEIGHT)
    }

    @Test
    fun timeThatIsHiddenMeanwhile_givesTheContentThePlaceOfTheBar() {
        show(node("Page", node("List", label("5 km")), timeText))
        assertTrue(top("5 km") >= BAR_HEIGHT)

        compose.runOnIdle { timeText.attributes["IsVisible"] = "false" }
        compose.waitForIdle()

        assertFalse(isTimeDrawn())
        assertTrue(top("5 km") < BAR_HEIGHT)
    }

    private fun assertLeavesTheTimeToTheBar(content: UiNode) {
        show(node("Page", content))

        assertFalse(isTimeDrawn())
        assertEquals(BAR_HEIGHT, top("5 km"), 1f)
    }

    private fun top(text: String): Float = compose.onNodeWithText(text).fetchSemanticsNode().positionInRoot.y

    private fun isTimeDrawn(): Boolean {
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
        val bar = Insets.of(0, BAR_HEIGHT.toInt(), 0, 0)
        val insets = WindowInsetsCompat.Builder()
            .setInsets(WindowInsetsCompat.Type.statusBars(), bar)
            .setInsetsIgnoringVisibility(WindowInsetsCompat.Type.statusBars(), bar)
            .setVisible(WindowInsetsCompat.Type.statusBars(), true)
            .build()
        // Compose asks for them only once it is composed, also on a watch.
        compose.runOnIdle { ViewCompat.dispatchApplyWindowInsets(view, insets) }
        compose.waitForIdle()
    }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text }).also { it.attributes["VerticalOptions"] = "Start" }

    private fun node(type: String, vararg children: UiNode) = UiNode(++lastId, type).also { it.children.addAll(children) }
}

private const val TIME_HEIGHT = 44

// Higher than any padding that a page has without it.
private const val BAR_HEIGHT = 120f
