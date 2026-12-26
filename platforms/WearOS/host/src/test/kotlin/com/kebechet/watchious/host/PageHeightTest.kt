package com.kebechet.watchious.host

import android.view.View
import android.view.ViewConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.height
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Pages without a List or ScrollView, which scroll only when their content is too high.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class PageHeightTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String?>()
    private lateinit var view: View

    @Test
    fun pageThatFits_doesNotScroll() {
        show(label("Distance"), button("Start"))

        assertScrolls(false)
        val middle = (bounds("Distance").top + bounds("Start").bottom) / 2
        assertEquals(96f, middle.value, 2f)
    }

    @Test
    fun pageThatIsTooHigh_scrollsToItsEnd() {
        show(button("One"), button("Two"), button("Three"), button("Four"))

        assertScrolls(true)
        assertTrue(bounds("Three").height >= 48.dp && bounds("Four").height >= 48.dp)
        compose.onNodeWithText("Four").performScrollTo().assertIsDisplayed()
    }

    @Test
    fun pageThatIsTooHigh_scrollsByTouchAndWithTheCrown() {
        show(button("One"), button("Two"), button("Three"), button("Four"))
        val start = bounds("One").top

        turnCrown(1f)
        val turned = bounds("One").top
        assertTrue("$start $turned", turned < start)

        compose.onRoot().performTouchInput { swipeUp() }
        compose.waitForIdle()
        assertTrue(bounds("One").top < turned)
    }

    @Test
    fun contentThatGetsSmaller_standsInTheMiddleAgain() {
        val page = show(button("One"), button("Two"), button("Three"), button("Four"))
        assertScrolls(true)

        compose.runOnIdle { page.children.removeRange(1, 4) }

        assertScrolls(false)
        assertEquals(96f, bounds("One").let { (it.top + it.bottom) / 2 }.value, 2f)
    }

    @Test
    fun contentThatGrows_scrolls() {
        val page = show(button("One"))
        assertScrolls(false)

        compose.runOnIdle { page.children.addAll(listOf(button("Two"), button("Three"), button("Four"))) }

        assertScrolls(true)
    }

    // Near the top and bottom of a round screen a row gets less width, and so a text more lines, than where the page scrolls. The page
    // changed between the two forever.
    @Test(timeout = 60_000)
    @Config(fontScale = 1.6f)
    fun contentThatFitsOnlyWhereItScrolls_scrolls() {
        for (words in 4..16) {
            val text = (1..words).joinToString(" ") { "word$it" }
            val page = if (words == 4) show(label(text), button("Start")) else page
            compose.runOnIdle {
                page.children.clear()
                page.children.addAll(listOf(label(text), button("Start $words")))
            }
            compose.waitForIdle()
            assertTrue(bounds("Start $words").height >= 48.dp)
        }
    }

    @Test
    fun spacer_whereThePageScrolls_isOnlyAsHighAsItMustBe() {
        show(button("One"), node("Spacer"), button("Two"), node("Spacer"), button("Three"), button("Four"))

        assertScrolls(true)
        assertTrue((bounds("Two").top - bounds("One").bottom) < 20.dp)
    }

    // It takes the height that is left, and would have none where that has no end.
    @Test
    fun picture_getsSmallerBeforeThePageScrolls() {
        show(button("One"), node("Image").with("Source", "golden_photo").with("AutomationId", "picture"), button("Two"))

        assertScrolls(false)
        assertTrue(compose.onNodeWithTag("picture").getUnclippedBoundsInRoot().height in 1.dp..80.dp)
    }

    @Test
    @Config(fontScale = 2f)
    fun firstLine_startsBelowTheTime() {
        show(label("One"), button("Two"), button("Three"), button("Four"))

        assertTrue("${bounds("One").top}", bounds("One").top >= 28.dp)
    }

    // Before the page scrolled, a turn of the crown changed the slider without a tap on it.
    @Test
    fun slider_onAPageThatIsTooHigh_keepsTheCrown() {
        show(node("Slider").with("Value", "3").with("Maximum", "10").also { it.events["changed"] = 1 }, button("One"), button("Two"), button("Three"))
        assertScrolls(true)

        turnCrown(1f)

        assertEquals(listOf("4.0"), sent)
    }

    @Test
    fun tabThatIsTooHigh_scrollsBeforeTheNextTabComes() {
        val tabs = node(
            "TabView",
            node("Tab", button("One"), button("Two"), button("Three"), button("Four")),
            node("Tab", label("Second tab")),
        )
        show(tabs)

        compose.onNodeWithText("Four").performScrollTo().assertIsDisplayed()
        assertTrue(bounds("Four").height >= 48.dp)
    }

    private lateinit var page: UiNode

    private fun show(vararg content: UiNode): UiNode {
        page = node("Page", *content).with("Route", "/")
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, value -> sent += value })
        }
        return page
    }

    private fun assertScrolls(expected: Boolean) {
        val scrolling = compose.onAllNodes(SemanticsMatcher.keyIsDefined(SemanticsProperties.VerticalScrollAxisRange)).fetchSemanticsNodes()
        assertEquals(expected, scrolling.isNotEmpty())
    }

    private fun bounds(text: String): DpRect = compose.onNodeWithText(text).getUnclippedBoundsInRoot()

    @OptIn(ExperimentalTestApi::class)
    private fun turnCrown(steps: Float) {
        val factor = ViewConfiguration.get(view.context).scaledVerticalScrollFactor
        compose.onRoot().performRotaryScrollInput {
            rotateToScrollVertically(steps * factor)
            advanceEventTime(16)
        }
        compose.waitForIdle()
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").with("Text", text)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }
}
