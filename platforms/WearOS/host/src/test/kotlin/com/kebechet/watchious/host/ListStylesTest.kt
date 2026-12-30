package com.kebechet.watchious.host

import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import kotlin.math.abs
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// List.Style (https://github.com/Kebechet/Watchious/issues/129).
@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class ListStylesTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun plainRows_keepTheirSize() {
        val list = show("Plain")
        swipe()
        assertTrue(shownRows().all { it.scale == 1f })

        compose.runOnIdle { list.attributes["Style"] = "Elliptical" }
        assertTrue(shownRows().any { it.scale < 0.95f })

        compose.runOnIdle { list.attributes.remove("Style") }
        assertTrue(shownRows().any { it.scale < 0.95f })
    }

    @Test
    fun rowOfACarousel_comesToRestInTheMiddleAfterASwipe() {
        show("Carousel")

        listOf(400f, 330f, 370f).forEach { distance ->
            swipe(distance)
            assertEquals(0f, distanceFromMiddle(), 2f)
        }
    }

    @Test
    fun rowOfACarousel_comesToRestInTheMiddleAfterATurnOfTheCrown() {
        show("Carousel")

        compose.onRoot().performRotaryScrollInput {
            repeat(4) {
                advanceEventTime(20)
                rotateToScrollVertically(64f)
            }
        }
        compose.waitForIdle()

        assertTrue("Still at its top", shownRows().first().text() != ROWS.first())
        assertEquals(0f, distanceFromMiddle(), 2f)
    }

    // Of the row that is nearest.
    private fun distanceFromMiddle(): Float = shownRows().minOf { abs(it.drawnBounds.center.y - MIDDLE) }

    private fun swipe(distance: Float = 400f) {
        compose.onRoot().performTouchInput { swipeUp(startY = 420f, endY = 420f - distance, durationMillis = 300) }
        compose.waitForIdle()
    }

    private fun shownRows(): List<SemanticsNode> = ROWS.mapNotNull { row ->
        compose.onAllNodesWithText(row).fetchSemanticsNodes().firstOrNull { it.drawnBounds.bottom > 0 && it.drawnBounds.top < 2 * MIDDLE }
    }

    private fun SemanticsNode.text(): String = config[SemanticsProperties.Text].single().text

    private fun show(style: String): UiNode {
        val list = node("List", "Style" to style)
        ROWS.forEach { list.children.add(node("Button", "Text" to it).also { row -> row.events["click"] = 1 }) }
        val page = node("Page", "Route" to "/").also { it.children.add(list) }
        val navigation = node("NavigationStack").also { it.children.add(page) }
        val root = UiNode(0, "#root").also { it.children.add(navigation) }
        compose.setContent { WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
        compose.onNodeWithText(ROWS.first()).assertExists()
        return list
    }

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private companion object {
        const val MIDDLE = 227f
        val ROWS = (1..20).map { "Row $it." }
    }
}
