package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// The shapes of Watchious.Controls.Shapes (https://github.com/Kebechet/Watchious/issues/131). shapes.png shows how they look.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class ShapesTest {
    @get:Rule
    val compose = createComposeRule()

    private var isAmbient by mutableStateOf(false)
    private lateinit var view: View

    @Test
    fun shape_hasAPlaceWithoutARequestedSize() {
        show(shape("ellipse", "Fill" to RED))

        assertSize(40, 40)
    }

    @Test
    fun path_isAsLargeAsItsFurthestPointAndHalfItsLine() {
        show(shape("path EvenOdd 5 0 60 20 M 5 0 L 60 20", "Stroke" to RED, "StrokeThickness" to "4"))

        assertSize(62, 22)
    }

    @Test
    fun outline_isWithinTheSize() {
        show(shape("ellipse", "Stroke" to RED, "StrokeThickness" to "8"))

        assertEquals(listOf(BLACK, RED, RED, BLACK), listOf(-1, 1, 7, 9).map { colorAt(it, 20) })
        assertEquals(listOf(BLACK, RED, RED, BLACK), listOf(31, 33, 39, 41).map { colorAt(20, it) })
    }

    @Test
    fun cornerRadius_isForItsOwnCorner() {
        show(shape("rectangle 0 20 0 0", "Fill" to RED))

        assertEquals(listOf(RED, BLACK, RED, RED), corners())
    }

    @Test
    fun arc_goesClockwiseFromTheTop() {
        show(shape("arc 0 90", "Stroke" to RED, "StrokeThickness" to "8"))

        assertEquals(listOf(BLACK, RED, BLACK, BLACK), quarters())
    }

    @Test
    fun arc_goesTheOtherWayWithANegativeLength() {
        show(shape("arc 0 -90", "Stroke" to RED, "StrokeThickness" to "8"))

        assertEquals(listOf(RED, BLACK, BLACK, BLACK), quarters())
    }

    @Test
    fun arc_isNotMirroredFromRightToLeft() {
        show(shape("arc 0 90", "Stroke" to RED, "StrokeThickness" to "8"), "FlowDirection" to "RightToLeft")

        assertEquals(listOf(BLACK, RED, BLACK, BLACK), quarters())
    }

    @Test
    fun path_isFilledByItsRule() {
        val twice = "0 0 40 40 M 0 0 L 40 0 L 40 40 L 0 40 Z M 10 10 L 30 10 L 30 30 L 10 30 Z"
        val path = shape("path EvenOdd $twice", "Fill" to RED)
        show(path)
        assertEquals(BLACK, colorAt(20, 20))

        change { path.attributes["Geometry"] = "path Nonzero $twice" }

        assertEquals(RED, colorAt(20, 20))
    }

    @Test
    fun path_getsIntoTheControlByItsStretch() {
        val square = "path EvenOdd 10 10 20 20 M 10 10 L 20 10 L 20 20 L 10 20 Z"
        val path = shape(square, "Fill" to RED, "WidthRequest" to "60", "HeightRequest" to "40")
        show(path)
        val points = listOf(1 to 1, 15 to 15, 30 to 20, 30 to 1, 30 to -3)
        assertEquals(listOf(BLACK, RED, BLACK, BLACK, BLACK), points.map { (x, y) -> colorAt(x, y) })

        change { path.attributes["Stretch"] = "Fill" }
        assertEquals(listOf(RED, RED, RED, RED, BLACK), points.map { (x, y) -> colorAt(x, y) })

        change { path.attributes["Stretch"] = "Uniform" }
        assertEquals(listOf(BLACK, RED, RED, RED, BLACK), points.map { (x, y) -> colorAt(x, y) })

        change { path.attributes["Stretch"] = "UniformToFill" }
        assertEquals(listOf(RED, RED, RED, RED, BLACK), points.map { (x, y) -> colorAt(x, y) })
    }

    @Test
    fun arc_movesToItsNewLength() {
        val arc = shape("arc 0 90", "Stroke" to RED, "StrokeThickness" to "8", "Animation" to "Linear 1")
        show(arc)

        change { arc.attributes["Geometry"] = "arc 0 270" }
        assertEquals(listOf(BLACK, RED, BLACK, BLACK), quarters())

        advance(500)
        assertEquals(listOf(BLACK, RED, RED, BLACK), quarters())

        advance(600)
        assertEquals(listOf(BLACK, RED, RED, RED), quarters())
    }

    @Test
    fun shape_ofAnotherKindIsThereAtOnce() {
        val shape = shape("ellipse", "Fill" to RED, "Animation" to "Linear 1")
        show(shape)
        assertEquals(List(4) { BLACK }, corners())

        change { shape.attributes["Geometry"] = "rectangle 0 0 0 0" }

        assertEquals(List(4) { RED }, corners())
    }

    @Test
    fun dimmedScreen_hasThinLinesOnly() {
        show(shape("rectangle 0 0 0 0", "Fill" to RED))
        assertTrue(isLit(20, 20))

        dim()

        assertEquals(listOf(false, true, false, false), listOf(-1, 1, 3, 20).map { isLit(it, 20) })
    }

    @Test
    fun dimmedScreen_hasAThinnerOutline() {
        show(shape("ellipse", "Stroke" to RED, "StrokeThickness" to "8"))

        dim()

        // In the middle of where it was.
        assertEquals(listOf(false, true, false, false), listOf(1, 4, 7, 20).map { isLit(it, 20) })
    }

    // Beside the corners, from the top left one clockwise.
    private fun corners() = listOf(1 to 1, 38 to 1, 38 to 38, 1 to 38).map { (x, y) -> colorAt(x, y) }

    // The middle of a ring's quarters, from the top left one clockwise.
    private fun quarters() = listOf(8 to 8, 31 to 8, 31 to 31, 8 to 31).map { (x, y) -> colorAt(x, y) }

    private fun assertSize(width: Int, height: Int) {
        compose.onNodeWithContentDescription(NAME).assertWidthIsEqualTo(width.dp).assertHeightIsEqualTo(height.dp)
    }

    private fun isLit(x: Int, y: Int) = colorAt(x, y) != BLACK

    // From the shape's top left, in dp.
    private fun colorAt(x: Int, y: Int): String {
        val bounds = compose.onNodeWithContentDescription(NAME).getUnclippedBoundsInRoot()
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(picture)) }
        val color = picture.getPixel(((bounds.left.value + x) * DENSITY).toInt(), ((bounds.top.value + y) * DENSITY).toInt())
        return "#%06XFF".format(color and 0xFFFFFF)
    }

    private fun dim() = change { isAmbient = true }

    private fun change(block: () -> Unit) {
        compose.runOnIdle(block)
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
        compose.waitForIdle()
    }

    private fun advance(milliseconds: Long) {
        compose.mainClock.advanceTimeBy(milliseconds)
        compose.waitForIdle()
    }

    private fun show(shape: UiNode, vararg pageAttributes: Pair<String, String>) {
        compose.mainClock.autoAdvance = false
        val page = node("Page", "Route" to "/", *pageAttributes).with(node("VStack").with(shape))
        val root = UiNode(0, "#root").with(node("NavigationStack").with(page))
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
        compose.waitForIdle()
        advance(1000)
    }

    private fun shape(geometry: String, vararg attributes: Pair<String, String>): UiNode =
        node("Shape", "Geometry" to geometry, "Description" to NAME, *attributes)

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private fun UiNode.with(vararg nodes: UiNode): UiNode = also { it.children.addAll(nodes) }

    private companion object {
        const val DENSITY = 2
        const val NAME = "Shape"
        const val RED = "#FF0000FF"
        const val BLACK = "#000000FF"
    }
}
