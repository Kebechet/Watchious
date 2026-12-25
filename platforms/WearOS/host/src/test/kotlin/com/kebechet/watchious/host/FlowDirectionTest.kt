package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeLeft
import androidx.compose.ui.test.swipeRight
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.style.ResolvedTextDirection
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Right-to-left layouts (https://github.com/Kebechet/Watchious/issues/127). flow-direction.png shows how the controls look in one.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class FlowDirectionTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()
    private lateinit var stack: UiNode
    private lateinit var view: View

    @Test
    fun pageWithoutADirection_hasTheThemes() {
        val page = page(row())
        show(page)
        assertFirstIsAtTheLeft(true)

        compose.runOnIdle { stack.attributes["FlowDirection"] = "RightToLeft" }
        assertFirstIsAtTheLeft(false)

        compose.runOnIdle { page.attributes["FlowDirection"] = "LeftToRight" }
        assertFirstIsAtTheLeft(true)

        compose.runOnIdle { page.attributes.remove("FlowDirection") }
        assertFirstIsAtTheLeft(false)

        compose.runOnIdle { stack.attributes.remove("FlowDirection") }
        assertFirstIsAtTheLeft(true)
    }

    // It needs the supportsRtl of the host's own manifest.
    @Test
    @Config(qualifiers = "ar-ldrtl-w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun watchInArabic_turnsTheAppAround_unlessTheThemeDecides() {
        show(page(row()))
        assertFirstIsAtTheLeft(false)

        compose.runOnIdle { stack.attributes["FlowDirection"] = "LeftToRight" }
        assertFirstIsAtTheLeft(true)
    }

    @Test
    fun unknownDirection_changesNothing() {
        show(page(row()), direction = "TopToBottom")

        assertFirstIsAtTheLeft(true)
    }

    @Test
    fun swipeToTheRight_goesBackInARightToLeftLayoutToo() {
        show(page(label("Below")), page(label("Page")), direction = "RightToLeft")

        compose.onRoot().performTouchInput { swipeLeft() }
        assertSent()

        compose.onRoot().performTouchInput { swipeRight() }
        assertSent("back 1")
    }

    @Test
    fun tabsSideBySide_turnTheOtherWayAround() {
        val tabs = node("TabView", "Style" to "HorizontalPage", "SelectedIndex" to "0")
            .with(node("Tab").with(label("Metrics")), node("Tab").with(label("Controls")))
        tabs.events["selected"] = SELECTED
        show(page(tabs), direction = "RightToLeft")

        compose.onRoot().performTouchInput { swipeRight(startX = centerX) }

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent("selected 1")
    }

    // A text runs as its first letter does, and starts where the layout does.
    @Test
    fun texts_keepTheirOwnDirection() {
        val start = "HorizontalTextAlignment" to "Start"
        show(page(label("5.2 km!", start), label("+1", start), label("\u0645\u0633\u0627\u0641\u0629", start)), direction = "RightToLeft")

        val (english, number, arabic) = listOf("5.2 km!", "+1", "\u0645\u0633\u0627\u0641\u0629").map(::layoutOf)

        assertEquals(ResolvedTextDirection.Ltr, english.getParagraphDirection(0))
        assertEquals(ResolvedTextDirection.Ltr, number.getParagraphDirection(0))
        assertEquals(ResolvedTextDirection.Rtl, arabic.getParagraphDirection(0))
        listOf(english, number, arabic).forEach { assertEquals(it.size.width.toFloat(), it.getLineRight(0), 1f) }
        assertTrue("${english.getLineLeft(0)}", english.getLineLeft(0) > english.size.width / 2)
    }

    @Test
    fun gradient_isTurnedAround() {
        val page = page()
        page.attributes["Background"] = "linear 0 0 1 0 #FF0000FF 0 #0000FFFF 1"
        show(page)
        assertTrue(isRedAtTheLeft())

        compose.runOnIdle { stack.attributes["FlowDirection"] = "RightToLeft" }

        assertTrue(!isRedAtTheLeft())
    }

    private fun isRedAtTheLeft(): Boolean {
        val picture = compose.runOnIdle { Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888).also { view.draw(Canvas(it)) } }
        val (left, right) = listOf(picture.width / 8, picture.width * 7 / 8).map { android.graphics.Color.red(picture.getPixel(it, picture.height / 2)) }
        return left > right
    }

    private fun assertFirstIsAtTheLeft(isAtTheLeft: Boolean) {
        val (first, second) = listOf("First", "Second").map { compose.onNodeWithText(it).getUnclippedBoundsInRoot().left }
        assertEquals("$first $second", isAtTheLeft, first < second)
    }

    private fun layoutOf(text: String): TextLayoutResult {
        val layouts = mutableListOf<TextLayoutResult>()
        compose.onNodeWithText(text).performSemanticsAction(SemanticsActions.GetTextLayoutResult) { it(layouts) }
        return layouts.single()
    }

    private fun assertSent(vararg events: String) = compose.runOnIdle { assertEquals(events.toList(), sent) }

    private fun show(vararg pages: UiNode, direction: String? = null) {
        stack = node("NavigationStack").with(*pages)
        stack.events["back"] = BACK
        direction?.let { stack.attributes["FlowDirection"] = it }
        val root = node("#root").with(stack)
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(
                root,
                error = null,
                onDismissError = {},
                dispatch = { handler, _, value -> sent += "${EVENT_NAMES[handler]} $value" },
            )
        }
    }

    private var nextId = 0

    private fun row() = node("HStack").with(label("First"), label("Second"))

    private fun page(vararg content: UiNode) = node("Page").with(*content)

    private fun label(text: String, vararg attributes: Pair<String, String>) =
        node("Label", *attributes).with(node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun node(type: String, vararg attributes: Pair<String, String>) = UiNode(nextId++, type).also { it.attributes.putAll(attributes) }

    private fun UiNode.with(vararg nodes: UiNode) = also { it.children.addAll(nodes) }

    private companion object {
        const val BACK = 1L
        const val SELECTED = 2L
        val EVENT_NAMES = mapOf(BACK to "back", SELECTED to "selected")
    }
}
