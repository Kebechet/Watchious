package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import org.robolectric.shadows.ShadowLog

// What C# draws in a GraphicsView (https://github.com/Kebechet/Watchious/issues/131). graphics.png shows how it looks.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class DrawingsTest {
    @get:Rule
    val compose = createComposeRule()

    private lateinit var view: View

    @Test
    fun drawing_isAsLargeAsItSays() {
        show("40 20\n${fill("#FF0000FF", 0, 0, 40, 20)}")

        compose.onNodeWithContentDescription(NAME).assertWidthIsEqualTo(40.dp).assertHeightIsEqualTo(20.dp)
        assertEquals(listOf(RED, RED), listOf(1 to 1, 38 to 18).map { (x, y) -> colorAt(x, y) })
    }

    @Test
    fun drawing_getsSmallerAsAWhole() {
        show("80 40\n${fill("#FF0000FF", 0, 0, 80, 40)}\n${fill("#0000FFFF", 60, 0, 20, 40)}", "WidthRequest" to "40", "HeightRequest" to "40")

        // Half as large, and in the middle of its height.
        assertEquals(listOf(BLACK, RED, RED, BLACK), listOf(8, 11, 28, 31).map { colorAt(5, it) })
        assertEquals(listOf(RED, BLUE), listOf(28, 32).map { colorAt(it, 20) })
    }

    @Test
    fun drawing_endsAtItsSides() {
        show("40 40\n${fill("#FF0000FF", -20, 10, 80, 20)}")

        assertEquals(listOf(BLACK, RED, RED, BLACK), listOf(-3, 1, 38, 42).map { colorAt(it, 20) })
    }

    @Test
    fun restore_goesBackToThePlaceAndTheClip() {
        show("40 40\nsave\ntransform\t1 0 0 1 20 0\nclip\t${rectangle(0, 0, 10, 40)}\n${fill("#FF0000FF", 0, 0, 40, 40)}\nrestore\n${fill("#0000FFFF", 0, 0, 10, 40)}")

        assertEquals(listOf(BLUE, BLACK, RED, BLACK), listOf(5, 15, 25, 35).map { colorAt(it, 20) })
    }

    // The points of a gradient are a part of its own rectangle.
    @Test
    fun gradient_isInItsRectangle() {
        show("40 40\nfill\t\tlinear 0 0 1 0 #FF0000FF 0 #0000FFFF 1\t15 0 10 0\t${rectangle(0, 0, 40, 40)}")

        assertEquals(listOf(RED, RED, BLUE, BLUE), listOf(1, 13, 27, 38).map { colorAt(it, 20) })
    }

    @Test
    fun unknownStep_isLeftOutAndReported() {
        show("40 40\nshadow\t3\n${fill("#FF0000FF", 0, 0, 40, 40)}")

        assertEquals(RED, colorAt(20, 20))
        assertEquals(1, ShadowLog.getLogs().count { "shadow 3" in it.msg })
    }

    @Test
    fun drawing_isDarkerOnTheDimmedScreen() {
        show("40 40\n${fill("#FF0000FF", 0, 0, 40, 40)}", isAmbient = true)

        assertEquals("#800000FF", colorAt(20, 20))
    }

    private fun fill(color: String, x: Int, y: Int, width: Int, height: Int) = "fill\t\t$color\t\t${rectangle(x, y, width, height)}"

    private fun rectangle(x: Int, y: Int, width: Int, height: Int): String {
        val right = x + width
        val bottom = y + height
        return "path Nonzero $x $y $right $bottom M $x $y L $right $y L $right $bottom L $x $bottom Z"
    }

    // From the drawing's top left, in dp.
    private fun colorAt(x: Int, y: Int): String {
        val bounds = compose.onNodeWithContentDescription(NAME).getUnclippedBoundsInRoot()
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(picture)) }
        val color = picture.getPixel(((bounds.left.value + x) * DENSITY).toInt(), ((bounds.top.value + y) * DENSITY).toInt())
        return "#%06XFF".format(color and 0xFFFFFF)
    }

    private fun show(drawing: String, vararg attributes: Pair<String, String>, isAmbient: Boolean = false) {
        val control = node("GraphicsView", "Drawing" to drawing, "Description" to NAME, *attributes)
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
        const val NAME = "Drawing"
        const val RED = "#FF0000FF"
        const val BLUE = "#0000FFFF"
        const val BLACK = "#000000FF"
    }
}
