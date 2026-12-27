package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertWidthIsAtLeast
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import org.robolectric.shadows.ShadowLog

// A Chart (https://github.com/Kebechet/Watchious/issues/131). charts.png shows how it looks.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class ChartsTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View

    @Test
    fun chart_isAsWideAsThePage() {
        show("Marks" to "0")

        compose.onNodeWithContentDescription(NAME).assertWidthIsAtLeast(200.dp).assertHeightIsEqualTo(100.dp)
    }

    @Test
    fun marks_areInTheWholeChart_withoutValuesBesideIt() {
        show("Marks" to "0\nbars\t$RED\t0\t0 0.5 0.5 1\nbars\t$BLUE\t0\t0.5 0 1 1", *SMALL)

        assertEquals(listOf(BLACK, RED, RED), listOf(28, 32, 58).map { colorAt(20, it) })
        assertEquals(listOf(RED, BLUE, BLUE), listOf(48, 52, 98).map { colorAt(it, 40) })
    }

    // The area ends where the longest of them starts, and is in the middle of the highest one.
    @Test
    fun values_haveTheirRoomAtTheEndAndBelow() {
        show(
            "Marks" to "0\nbars\t$RED\t0\t0 0 1 1", "XLabels" to "0\t0\t1\n1\t0\t2", "YLabels" to "1\t0\t0\n0\t0\t10,000", *SMALL)

        assertEquals(listOf(RED, BLACK), listOf(40, 66).map { colorAt(it, 20) })
        assertEquals(listOf(BLACK, RED, RED), listOf(2, 12, 40).map { colorAt(20, it) })
        assertTrue(hasText(70..99, 0..14))
        assertTrue(hasText(90..99, 38..52))
        assertTrue(hasText(0..10, 48..59))
    }

    @Test
    fun values_withoutRoomBesideEachOther_areEverySecondOne() {
        show("Marks" to "0", "XLabels" to (0..4).joinToString("\n") { "${it / 4.0}\t1\t12:00" }, *SMALL)

        // Those at 0 and 50 with their lines, but not the ones between them.
        assertEquals(listOf(true, false, true, false), (0..3).map { hasText((it * 25 - 1).coerceAtLeast(0)..(it * 25 + 1), 0..40) })
        assertFalse(hasText(28..34, 46..59))
        assertTrue(hasText(36..64, 46..59))
    }

    @Test
    fun line_isAsWideAsItSays_andNotCutAtTheEnds() {
        show("Marks" to "3\nline\t$RED\t6\t\tpath Nonzero 0 0 1 1 M 0 0 L 1 0", *SMALL)

        assertEquals(listOf(RED, RED, BLACK), listOf(0, 5, 7).map { colorAt(50, it) })
        assertEquals(listOf(RED, RED), listOf(1, 98).map { colorAt(it, 3) })
    }

    @Test
    fun line_withDashes_hasGapsOfItsWidth() {
        show("Marks" to "2\nline\t$RED\t4\t2 3\tpath Nonzero 0 0 1 1 M 0 0.5 L 1 0.5", *SMALL)

        // 8 dp, a gap of 12, and the next one.
        assertEquals(listOf(RED, RED, BLACK, BLACK, RED), listOf(3, 8, 12, 20, 24).map { colorAt(it, 30) })
    }

    @Test
    fun points_areAroundTheirPlace() {
        show("Marks" to "5\npoints\t$RED\t10\t0 0 1 1 0.5 0.5", *SMALL)

        assertEquals(listOf(RED, RED, RED, BLACK), listOf(5 to 1, 95 to 58, 50 to 34, 50 to 40).map { (x, y) -> colorAt(x, y) })
    }

    @Test
    fun gradient_isOverTheWholeChart() {
        show("Marks" to "0\nbars\tlinear 0 0 0 1 $RED 0 $RED 0.5 $BLUE 0.5 $BLUE 1\t0\t0 0 0.2 1 0.5 0.6 0.7 1", *SMALL)

        assertEquals(listOf(RED, BLUE), listOf(5, 55).map { colorAt(10, it) })
        assertEquals(BLUE, colorAt(60, 40))
    }

    @Test
    fun note_isAboveItsLine_orBelowItAtTheTop() {
        show("Marks" to "0\nnote\ty\t0.5\tGoal", *SMALL)
        assertEquals(listOf(true, false), listOf(14..29, 31..50).map { hasText(0..30, it) })
    }

    @Test
    fun note_atTheTop_isBelowItsLine() {
        show("Marks" to "0\nnote\ty\t0\tGoal\nnote\tx\t1\tEnd", *SMALL)

        assertTrue(hasText(0..30, 1..16))
        // The other one is before its line, as there is no room after it.
        assertTrue(hasText(70..95, 0..15))
        assertFalse(hasText(97..99, 0..15))
    }

    @Test
    fun unknownMark_isLeftOutAndReported() {
        show("Marks" to "0\nsector\t3\nbars\t$RED\t0\t0 0 1 1", *SMALL)

        assertEquals(RED, colorAt(20, 20))
        assertEquals(1, ShadowLog.getLogs().count { "sector 3" in it.msg })
    }

    // Most of it has to stay black.
    @Test
    fun chart_isThinAndDarkerOnTheDimmedScreen() {
        show(
            "Marks" to "0\narea\t1\t$RED\tpath Nonzero 0 0 1 1 M 0 0.5 L 0.4 0.5 L 0.4 1 L 0 1 Z\nbars\t$RED\t0\t0.5 0 1 1"
                + "\nline\t$RED\t10\t\tpath Nonzero 0 0 1 1 M 0 0.25 L 0.4 0.25",
            *SMALL, isAmbient = true)

        assertEquals(BLACK, colorAt(20, 45))
        assertEquals(listOf("#800000FF", BLACK), listOf(1, 10).map { colorAt(50 + it - 1, 30) })
        assertEquals(listOf(BLACK, "#800000FF", BLACK), listOf(12, 15, 18).map { colorAt(20, it) })
    }

    private fun hasText(across: IntRange, down: IntRange): Boolean = across.any { x -> down.any { y -> colorAt(x, y) != BLACK } }

    private val picture by lazy {
        Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888).also { compose.runOnIdle { view.draw(Canvas(it)) } }
    }

    private val bounds by lazy { compose.onNodeWithContentDescription(NAME).getUnclippedBoundsInRoot() }

    // From the chart's top left, in dp.
    private fun colorAt(x: Int, y: Int): String {
        val color = picture.getPixel(((bounds.left.value + x) * DENSITY).toInt(), ((bounds.top.value + y) * DENSITY).toInt())
        return "#%06XFF".format(color and 0xFFFFFF)
    }

    private fun show(vararg attributes: Pair<String, String>, isAmbient: Boolean = false) {
        val control = node("Chart", "Description" to NAME, *attributes)
        val page = node("Page", "Route" to "/").with(node("VStack").with(control))
        val root = UiNode(0, "#root").with(node("NavigationStack").with(page))
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
        compose.waitForIdle()
    }

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private fun UiNode.with(vararg nodes: UiNode): UiNode = also { it.children.addAll(nodes) }

    private companion object {
        const val DENSITY = 2
        const val NAME = "Chart"
        const val RED = "#FF0000FF"
        const val BLUE = "#0000FFFF"
        const val BLACK = "#000000FF"
        val SMALL = arrayOf("WidthRequest" to "100", "HeightRequest" to "60")
    }
}
