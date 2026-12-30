package com.kebechet.watchious.host

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// A ScrollView with a horizontal Orientation (https://github.com/Kebechet/Watchious/issues/129). The screen is 454 pixels wide.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class HorizontalScrollTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun controls_areBesideEachOtherAndGoOnBehindTheScreen() {
        show(node("List", button("Above"), scrollView(8)))

        assertEquals(bounds("Item 1").center.y, bounds("Item 2").center.y, 1f)
        assertTrue(bounds("Item 2").left > bounds("Item 1").right)
        compose.onNodeWithText("Item 8").assertIsNotDisplayed()
    }

    @Test
    fun firstControl_isInLineWithTheOtherRows() {
        show(node("List", button("Above"), scrollView(8)))

        assertEquals(bounds("Above").left, bounds("Item 1").left, 1.5f)
    }

    @Test
    fun swipe_scrollsToTheScreensEdges() {
        show(node("List", button("Above"), scrollView(8)))

        swipe("Item 1", -200f)

        val first = generateSequence(1) { it + 1 }.first { bounds("Item $it").right > 0 }
        assertTrue("${bounds("Item $first")}", bounds("Item $first").left < bounds("Above").left)
        compose.onNodeWithText("Item $first").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun fingerThatRestedBeforeItIsLifted_scrollsNoFurther() {
        show(node("List", button("Above"), scrollView(8)))
        compose.onRoot().performTouchInput {
            down(bounds("Item 1").center)
            repeat(10) { moveBy(Offset(-15f, 0f), delayMillis = 10) }
        }
        val place = bounds("Item 2")

        compose.onRoot().performTouchInput {
            advanceEventTime(300)
            up()
        }
        compose.waitForIdle()

        assertEquals(place.left, bounds("Item 2").left, 1f)
    }

    @Test
    fun lastControl_endsWhereTheRowsEnd() {
        val view = scrollView(8)
        show(node("List", button("Above"), view))

        scroll(view, "1 true End")

        assertEquals(bounds("Above").right, bounds("Item 8").right, 1.5f)
        assertSent("scrolledto 1")
    }

    @Test
    fun tap_isTheControls() {
        show(node("List", scrollView(8)))

        compose.onNodeWithText("Item 2").performClick()

        assertSent("click Item 2")
    }

    @Test
    fun swipeToTheRightAtTheStart_goesBack() {
        showPages(label("Below"), node("List", scrollView(8)))

        swipe("Item 2", 260f)

        assertSent("back 1")
    }

    @Test
    fun swipeToTheRightInTheMiddle_scrollsBack() {
        showPages(label("Below"), node("List", scrollView(8)))
        swipe("Item 1", -200f)
        val before = bounds("Item 3").left

        swipe("Item 3", 60f)

        assertTrue(bounds("Item 3").left > before)
        assertSent()
    }

    @Test
    fun swipeThatScrollsNothing_isNoClick() {
        show(node("List", scrollView(1)))

        swipe("Item 1", -60f)

        assertSent()
    }

    @Test
    fun fewControls_areInTheMiddle() {
        show(node("List", node("HorizontalScrollView", label("One"), label("Two"))))

        assertEquals(227f, (bounds("One").left + bounds("Two").right) / 2, 2f)
    }

    @Test
    fun longText_isAsWideAsTheViewAndWraps() {
        val text = "Three sets of twelve squats, then rest for a minute and drink some water"
        show(node("List", button("Above"), node("HorizontalScrollView", label(text), label("Next"))))

        assertTrue("${bounds(text)}", bounds(text).width <= 454f && bounds(text).height > 2 * bounds("Next").height)
    }

    @Test
    fun longTextInARowOrAGrid_wrapsToo() {
        val text = "Three sets of twelve squats, then rest for a minute and drink some water"
        val other = "Two sets of twenty lunges, then rest for a minute and walk around the room"
        show(node("List", node("HorizontalScrollView", node("HStack", label(text), label("Next")), node("Grid", node("GridRow", label(other), label("Last"))))))

        listOf(text, other).forEach { assertTrue("${bounds(it)}", bounds(it).width <= 454f && bounds(it).height > 2 * bounds("Next").height) }
        assertTrue(bounds("Next").left > bounds(text).right)
    }

    @Test
    fun inAnHStack_itGetsWhatIsLeft() {
        show(node("HStack", label("Tags"), scrollView(8)))

        assertTrue(bounds("Item 1").left > bounds("Tags").right)
        compose.onNodeWithText("Tags").assertIsDisplayed()

        swipe("Item 1", -150f)
        // It is cut off at its own edge.
        assertTrue(compose.onNodeWithText("Item 1").fetchSemanticsNode().boundsInRoot.let { it.isEmpty || it.left >= bounds("Tags").right })
    }

    @Test
    fun startsAtItsEnd() {
        show(node("List", scrollView(8).also { it.attributes["StartsAtEnd"] = "true" }))

        compose.onNodeWithText("Item 8").assertIsDisplayed()
        compose.onNodeWithText("Item 1").assertIsNotDisplayed()
    }

    @Test
    fun controlInIt_comesToTheCenter() {
        val view = scrollView(8)
        show(node("List", view))
        val item = view.children[4]

        scroll(view, "1 true Center", item, SCROLL_INTO_VIEW)

        assertEquals(227f, bounds("Item 5").center.x, 3f)
        assertSent("scrolledintoview 1")
    }

    @Test
    fun rightToLeftLanguage_startsAtTheRightAndScrollsTheOtherWay() {
        val view = scrollView(8)
        showPages(label("Below"), node("List", label("Above", "HorizontalOptions" to "Start"), view), flowDirection = "RightToLeft")
        assertTrue(bounds("Item 2").right < bounds("Item 1").left)
        assertTrue(bounds("Item 1").right > 380)

        swipe("Item 2", 150f)
        assertTrue(bounds("Item 1").right > 454)

        scroll(view, "1 true Center", view.children[4], SCROLL_INTO_VIEW)
        assertEquals(227f, bounds("Item 5").center.x, 3f)

        scroll(view, "2 false End")
        compose.onNodeWithText("Item 8").assertIsDisplayed()
        // At the end nothing comes with a swipe to the right, so it goes back.
        swipe("Item 8", 260f)
        assertSent("scrolledintoview 1", "scrolledto 2", "back 1")
    }

    @Test
    fun talkBack_scrollsIt() {
        show(node("List", scrollView(8)))
        val before = bounds("Item 1").left

        val view = compose.onNode(SemanticsMatcher.keyIsDefined(SemanticsProperties.HorizontalScrollAxisRange) and SemanticsMatcher.keyIsDefined(SemanticsActions.ScrollBy))
        compose.runOnIdle { view.fetchSemanticsNode().config[SemanticsActions.ScrollBy].action!!(100f, 0f) }
        compose.waitForIdle()

        assertEquals(before - 100f, bounds("Item 1").left, 1f)
    }

    @Test
    fun inATabView_itScrollsBeforeTheTabTurns() {
        val tabs = node("TabView", node("Tab", scrollView(8)), node("Tab", label("Second")), attributes = mapOf("Style" to "HorizontalPage"))
        show(tabs)

        swipe("Item 1", -150f)

        assertTrue(bounds("Item 1").left < 0)
        compose.onNodeWithText("Second").assertDoesNotExistOrIsHidden()
    }

    private fun androidx.compose.ui.test.SemanticsNodeInteraction.assertDoesNotExistOrIsHidden() {
        val isShown = runCatching { assertIsDisplayed() }.isSuccess
        assertEquals(false, isShown)
    }

    private fun swipe(text: String, distance: Float) {
        val center = bounds(text).center
        compose.onRoot().performTouchInput { swipe(center, center + Offset(distance, 0f), durationMillis = 500) }
        compose.waitForIdle()
    }

    private fun scroll(container: UiNode, value: String, node: UiNode = container, attribute: String = SCROLL_TO) {
        compose.runOnUiThread { container.scrollRequests += ScrollRequest(node, attribute, value) }
        compose.waitForIdle()
    }

    private fun bounds(text: String): Rect = compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds

    private fun assertSent(vararg names: String) = compose.runOnIdle { assertEquals(names.toList(), sent) }

    private fun show(content: UiNode) = showPages(content)

    private fun showPages(vararg contents: UiNode, flowDirection: String? = null) {
        val pages = contents.map { node("Page", it, attributes = mapOf("Route" to "/${it.id}")) }
        val navigation = node("NavigationStack", *pages.toTypedArray(), attributes = if (flowDirection == null) emptyMap() else mapOf("FlowDirection" to flowDirection))
        navigation.listen("back")
        val root = node("#root", navigation)
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, value ->
                sent += listOfNotNull(events[handler.toInt()], value).joinToString(" ")
            })
        }
        compose.waitForIdle()
    }

    private val events = mutableListOf<String>()

    private fun UiNode.listen(event: String, name: String = event) {
        this.events[event] = this@HorizontalScrollTest.events.size.toLong()
        this@HorizontalScrollTest.events += name
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode, attributes: Map<String, String> = emptyMap()) = UiNode(nextId++, type).also { node ->
        children.forEach { it.parent = node }
        node.children += children
        node.attributes.putAll(attributes)
        if (type == "HorizontalScrollView") {
            node.listen("scrolledto")
        }
    }

    private fun scrollView(count: Int) = node("HorizontalScrollView", *(1..count).map { button("Item $it") }.toTypedArray())

    private fun button(text: String) = node("Button", attributes = mapOf("Text" to text)).also {
        it.listen("click", "click $text")
        it.listen("scrolledintoview")
    }

    private fun label(text: String, vararg attributes: Pair<String, String>) =
        node("Label", node("#text").also { it.text = text }, attributes = attributes.toMap())
}
