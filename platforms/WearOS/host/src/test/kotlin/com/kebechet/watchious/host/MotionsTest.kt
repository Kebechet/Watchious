package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Rect
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.MotionDurationScale
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.click
import androidx.compose.ui.test.junit4.createComposeRule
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

// Controls that are drawn larger, turned or away from their place, on their way there and again and again
// (https://github.com/Kebechet/Watchious/issues/128).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class MotionsTest {
    // As the watch does it from its setting of that name: Settings.Global.ANIMATOR_DURATION_SCALE.
    private val timeScale = object : MotionDurationScale {
        override var scaleFactor by mutableFloatStateOf(1f)
    }

    @get:Rule
    val compose = createComposeRule(effectContext = timeScale)

    private var isAmbient by mutableStateOf(false)
    private var isMotionReduced by mutableStateOf(false)
    private lateinit var view: View
    private val dispatched = mutableListOf<Long>()

    @Test
    fun transform_isThereAtOnceWithTheControl() {
        show(box("Transform" to "2 0 10 -5", "Animation" to "Linear 1"))

        assertBox(width = 160, height = 80, x = 20, y = -10)
    }

    @Test
    fun rotation_turnsTheControlClockwise() {
        // Only its left half is red.
        show(box("Background" to "linear 0 0 1 0 #FF0000FF 0 #FF0000FF 0.5 #00000000 0.5 #00000000 1", "Transform" to "1 90 0 0"))

        // The left is at the top now.
        val red = redArea()
        assertEquals(40, red.width())
        assertTrue("$red", red.exactCenterY() < MIDDLE - 10)
    }

    @Test
    fun transform_leavesWhatIsAroundItInItsPlace() {
        val other = box("Background" to "#0000FFFF")
        val moved = box()
        show(moved, other)
        val before = areaOf { red, _, blue -> blue > 200 && red < 20 }

        change { moved.attributes["Transform"] = "1.5 0 0 -40" }

        assertEquals(before, areaOf { red, _, blue -> blue > 200 && red < 20 })
    }

    @Test
    fun transform_isntCutOffInARowOfAList() {
        val row = box("WidthRequest" to "400", "HeightRequest" to "120")
        show(node("List").also { it.children.add(row) })
        val before = redArea()

        change { row.attributes["Transform"] = "1 0 8 0" }

        val after = redArea()
        assertEquals(before.left + 16, after.left)
        assertEquals(before.right + 16, after.right)
    }

    @Test
    fun transform_thatComesLaterStartsFromTheControlAsItWas() {
        val box = box("Animation" to "Linear 1")
        show(box)

        change { box.attributes["Transform"] = "2 0 0 0" }
        assertBox(width = 80, height = 40)

        advance(500)
        assertBox(width = 120, height = 60)

        advance(600)
        assertBox(width = 160, height = 80)

        change { box.attributes.remove("Transform") }
        advance(500)
        assertBox(width = 120, height = 60)
    }

    @Test
    fun motion_movesEachKindInItsOwnTime() {
        val box = box("Animation" to "Linear 10")
        show(box)

        change {
            box.attributes["Transform"] = "2 0 40 0"
            box.attributes["Motion"] = "Scale Linear 1, Translation Linear 2"
        }
        advance(500)
        assertBox(width = 120, height = 60, x = 20)

        // C# has seen the end of the first one, and what is still on its way goes on.
        advance(600)
        change { box.attributes["Motion"] = "Translation Linear 2" }
        advance(400)
        assertBox(width = 160, height = 80, x = 60)
    }

    @Test
    fun motion_canFadeTheControl() {
        val box = box()
        show(box)

        change {
            box.attributes["Opacity"] = "0"
            box.attributes["Motion"] = "Opacity Linear 1"
        }
        advance(500)

        assertEquals(128f, redOfMiddle().toFloat(), 4f)
    }

    @Test
    fun motion_withLessMotionIsThereAtOnce() {
        isMotionReduced = true
        val box = box()
        show(box)

        change {
            box.attributes["Transform"] = "2 0 0 0"
            box.attributes["Motion"] = "Scale Linear 1"
        }
        advance(32)

        assertBox(width = 160, height = 80)
    }

    @Test
    fun touches_areTakenWhereTheControlIsDrawn() {
        val box = box("Transform" to "1 0 60 0").also { it.events["tapped"] = 7 }
        show(box)

        compose.onRoot().performTouchInput { click(Offset(MIDDLE, MIDDLE)) }
        assertEquals(emptyList<Long>(), dispatched)

        compose.onRoot().performTouchInput { click(Offset(MIDDLE + 120, MIDDLE)) }
        assertEquals(listOf(7L), dispatched)
    }

    @Test
    fun pulse_growsAndShrinksAgainAndAgain() {
        val box = showRepeating("Pulse 1 1.5")

        advance(500)
        assertBox(width = 120, height = 60, tolerance = 3)
        advance(500)
        assertBox(width = 80, height = 40, tolerance = 3)
        advance(500)
        assertBox(width = 120, height = 60, tolerance = 3)

        change { box.attributes.remove("RepeatingAnimation") }
        assertBox(width = 80, height = 40)
    }

    @Test
    fun pulse_goesOnFromWhereItIsAtAnotherPace() {
        val box = showRepeating("Pulse 1 1.5")
        advance(500)

        change { box.attributes["RepeatingAnimation"] = "Pulse 4 1.5" }
        assertBox(width = 120, height = 60, tolerance = 3)

        advance(2000)
        assertBox(width = 80, height = 40, tolerance = 3)
    }

    @Test
    fun pulse_countsWithTheControlsOwnScale() {
        showRepeating("Pulse 1 1.5", "Transform" to "2 0 0 0")
        advance(500)

        assertBox(width = 240, height = 120, tolerance = 5)
    }

    @Test
    fun fade_goesToItsOpacity() {
        showRepeating("Fade 1 0.2")
        advance(500)

        assertEquals(51f, redOfMiddle().toFloat(), 6f)
    }

    @Test
    fun spin_turnsAllTheTime() {
        showRepeating("Spin 1")
        advance(250)

        assertBox(width = 40, height = 80, tolerance = 9)
    }

    @Test
    fun repeatingAnimation_restsOnTheDimmedScreenAndWithLessMotion() {
        val box = showRepeating("Pulse 1 1.5")
        box.children.add(node(UiNode.TEXT_TYPE).also { it.text = "0" })
        advance(500)

        change { isMotionReduced = true }
        advance(300)
        assertBox(width = 80, height = 40)

        change {
            isMotionReduced = false
            isAmbient = true
        }
        advance(300)
        val dimmed = draw()
        change { box.attributes.remove("RepeatingAnimation") }
        assertTrue(dimmed.sameAs(draw()))
    }

    @Test
    fun pulse_restsWhileTheWatchGivesAnimationsNoTime() {
        showRepeating("Pulse 1 2")
        advance(500)
        assertTrue("${redArea()}", redArea().width() > 120)

        change { timeScale.scaleFactor = 0f }
        advance(500)

        assertEquals(80, redArea().width())

        change { timeScale.scaleFactor = 1f }
        advance(500)

        assertTrue("${redArea()}", redArea().width() > 120)
    }

    // A tolerance for a frame more or less.
    private fun assertBox(width: Int, height: Int, x: Int = 0, y: Int = 0, tolerance: Int = 2) {
        val area = redArea()
        assertEquals("width of $area", width.toFloat(), area.width().toFloat(), tolerance.toFloat())
        assertEquals("height of $area", height.toFloat(), area.height().toFloat(), tolerance.toFloat())
        assertEquals("x of $area", MIDDLE + x, area.exactCenterX(), 2f)
        assertEquals("y of $area", MIDDLE + y, area.exactCenterY(), 2f)
    }

    private fun redArea(): Rect = areaOf { red, _, blue -> red > 60 && blue < 20 }

    private fun areaOf(isPart: (red: Int, green: Int, blue: Int) -> Boolean): Rect {
        val picture = draw()
        val area = Rect(picture.width, picture.height, 0, 0)
        for (x in 0 until picture.width) {
            for (y in 0 until picture.height) {
                val color = picture.getPixel(x, y)
                if (isPart(color shr 16 and 255, color shr 8 and 255, color and 255)) {
                    area.union(x, y, x + 1, y + 1)
                }
            }
        }
        return area
    }

    private fun redOfMiddle(): Int = draw().getPixel(MIDDLE.toInt(), MIDDLE.toInt()) shr 16 and 255

    private fun draw(): Bitmap {
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(picture).also { it.drawColor(Color.BLACK) }) }
        return picture
    }

    private fun advance(milliseconds: Long) = compose.mainClock.advanceTimeBy(milliseconds)

    // As one batch from C#, and drawn once.
    private fun change(block: () -> Unit) {
        compose.runOnIdle(block)
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
        compose.waitForIdle()
    }

    private fun show(vararg controls: UiNode) {
        compose.mainClock.autoAdvance = false
        val content = controls.singleOrNull()?.takeIf { it.type == "List" } ?: node("VStack").also { it.children.addAll(controls) }
        val page = node("Page", "Route" to "/").also { it.children.add(content) }
        val navigation = node("NavigationStack").also { it.children.add(page) }
        val root = UiNode(0, "#root").also { it.children.add(navigation) }
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient, LocalReduceMotion provides isMotionReduced) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> dispatched += handler })
            }
        }
        compose.waitForIdle()
        advance(1000)
        compose.waitForIdle()
    }

    // From the start of its first round.
    private fun showRepeating(animation: String, vararg attributes: Pair<String, String>): UiNode {
        val box = box(*attributes)
        show(box)
        change { box.attributes["RepeatingAnimation"] = animation }
        return box
    }

    // 80x40 pixels in the middle of the screen.
    private fun box(vararg attributes: Pair<String, String>): UiNode =
        node("Label", "WidthRequest" to "40", "HeightRequest" to "20", "Background" to "#FF0000FF", *attributes)

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private companion object {
        const val MIDDLE = 227f
    }
}
