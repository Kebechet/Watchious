package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Rect
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.click
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performTouchInput
import androidx.wear.compose.foundation.LocalReduceMotion
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// What stands for a control while the page loads (https://github.com/Kebechet/Watchious/issues/129).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class PlaceholdersTest {
    @get:Rule
    val compose = createComposeRule()

    private var isAmbient by mutableStateOf(false)
    private var isMotionReduced by mutableStateOf(false)
    private lateinit var view: View
    private val sent = mutableListOf<String>()

    @Test
    fun text_isABlockForEachOfItsLines() {
        isMotionReduced = true
        val label = label("A text that is long enough for two lines")
        show(label)
        val text = areaOf(ANY)

        change { label.attributes["IsPlaceholder"] = "true" }

        val blocks = areaOf(ANY)
        assertEquals(text.left.toFloat(), blocks.left.toFloat(), 6f)
        assertEquals(text.right.toFloat(), blocks.right.toFloat(), 6f)
        // They are faint, with a gap between the lines.
        assertEquals(0, areaOf(BRIGHT).width())
        val middle = blocks.centerX()
        val isDrawn = pixels { bitmap -> (blocks.top until blocks.bottom).map { Color.red(bitmap.getPixel(middle, it)) > 20 } }
        assertEquals(2, isDrawn.zipWithNext().count { (above, below) -> above && !below } + 1)
    }

    @Test
    fun control_getsItsContentBack() {
        val label = label("Steps", "IsPlaceholder" to "true")
        show(label)
        assertEquals(0, areaOf(BRIGHT).width())

        change { label.attributes.remove("IsPlaceholder") }

        assertTrue(areaOf(BRIGHT).width() > 40)
        compose.onNodeWithText("Steps").assertExists()
    }

    @Test
    fun light_runsOverTheBlocks() {
        show(label("Steps and more steps", "IsPlaceholder" to "true"))

        assertTrue("${looks()}", looks().size > 1)

        change { isMotionReduced = true }
        assertEquals(1, looks().size)

        change {
            isMotionReduced = false
            isAmbient = true
        }
        assertEquals(1, looks().size)
    }

    @Test
    fun button_cantBeTapped() {
        val button = node("Button", "Text" to "Start").also { it.events["click"] = 7 }
        val group = node("VStack", "IsPlaceholder" to "true").also { it.children.add(button) }
        show(group)

        compose.onRoot().performTouchInput { click(center) }
        compose.mainClock.advanceTimeBy(500)
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }

        change { group.attributes.remove("IsPlaceholder") }
        compose.onRoot().performTouchInput { click(center) }
        compose.mainClock.advanceTimeBy(500)
        compose.runOnIdle { assertEquals(listOf("7"), sent) }
    }

    @Test
    fun talkBack_onlySaysTheDescription() {
        val label = label("12 km")
        val group = node("VStack", "IsPlaceholder" to "true", "AutomationId" to "run").also { it.children.add(label) }
        show(group)

        compose.onNodeWithText("12 km").assertDoesNotExist()
        compose.onNodeWithTag("run").assertExists()

        change { group.attributes["Description"] = "Loading" }
        compose.onNodeWithText("12 km").assertDoesNotExist()
        compose.onNodeWithTag("run").assertContentDescriptionEquals("Loading")

        change { group.attributes.remove("IsPlaceholder") }
        compose.onNodeWithContentDescription("Loading").assertExists()
    }

    @Test
    fun picture_thatIsntKnownYetHasItsSize() {
        isMotionReduced = true
        show(node("Image", "WidthRequest" to "40", "HeightRequest" to "30", "IsPlaceholder" to "true"))

        val block = areaOf(ANY)

        assertEquals(80, block.width())
        assertEquals(60, block.height())
    }

    // During two of its rounds.
    private fun looks(): Set<Int> = (0 until 20).map {
        compose.mainClock.advanceTimeBy(100)
        pixels { bitmap -> IntArray(WIDTH) { x -> bitmap.getPixel(x, WIDTH / 2) }.contentHashCode() }
    }.toSet()

    private fun areaOf(isMeant: (Int) -> Boolean): Rect = pixels { bitmap ->
        val area = Rect()
        // Below the time.
        for (y in 80 until WIDTH) {
            for (x in 0 until WIDTH) {
                if (isMeant(bitmap.getPixel(x, y))) {
                    area.union(Rect(x, y, x + 1, y + 1))
                }
            }
        }
        area
    }

    private fun <T> pixels(read: (Bitmap) -> T): T = compose.runOnIdle {
        val bitmap = Bitmap.createBitmap(WIDTH, WIDTH, Bitmap.Config.ARGB_8888)
        view.draw(Canvas(bitmap))
        read(bitmap)
    }

    private fun change(action: () -> Unit) {
        compose.runOnIdle(action)
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
        compose.waitForIdle()
    }

    private fun show(control: UiNode) {
        compose.mainClock.autoAdvance = false
        val content = node("VStack").also { it.children.add(control) }
        val page = node("Page", "Route" to "/").also { it.children.add(content) }
        val navigation = node("NavigationStack").also { it.children.add(page) }
        val root = UiNode(0, "#root").also { it.children.add(navigation) }
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient, LocalReduceMotion provides isMotionReduced) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> sent += handler.toString() })
            }
        }
        compose.waitForIdle()
        compose.mainClock.advanceTimeBy(1000)
        compose.waitForIdle()
    }

    private fun label(text: String, vararg attributes: Pair<String, String>): UiNode =
        node("Label", *attributes).also { it.children.add(UiNode(++lastId, UiNode.TEXT_TYPE).also { content -> content.text = text }) }

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private companion object {
        const val WIDTH = 454
        val ANY = { pixel: Int -> Color.red(pixel) > 20 }
        val BRIGHT = { pixel: Int -> Color.red(pixel) > 180 }
    }
}
