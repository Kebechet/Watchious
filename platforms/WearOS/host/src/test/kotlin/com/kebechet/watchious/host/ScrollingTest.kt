package com.kebechet.watchious.host

import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasScrollToIndexAction
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performScrollToIndex
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// The screen is 454 pixels high.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class ScrollingTest {
    @get:Rule
    val compose = createComposeRule()

    private val answers = mutableListOf<Pair<Long, String?>>()
    private val ranges = mutableListOf<String?>()

    @Test
    fun rowToTheCenter_isInTheMiddleOfTheScreen() {
        val list = show(list(20))

        scroll(list, SCROLL_TO, "1 true Row 11 Center")

        assertEquals(227f, middle("Row 12"), 3f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_TO to "1"), answers)
    }

    @Test
    fun rowToTheStart_isWhereTheFirstRowWas() {
        val list = show(list(20))
        val start = compose.onNodeWithText("Row 1").top()

        scroll(list, SCROLL_TO, "1 true Row 11 Start")

        assertEquals(start, compose.onNodeWithText("Row 12").top(), 3f)
    }

    @Test
    fun rowToTheEnd_isWhereTheLastRowWouldBe() {
        val list = show(list(20))
        scroll(list, SCROLL_TO, "1 false End")
        val end = bottom("Row 20")

        scroll(list, SCROLL_TO, "2 true Row 4 End")

        assertEquals(end, bottom("Row 5"), 3f)
    }

    @Test
    fun rowThatIsOnTheScreen_staysThereWithMakeVisible() {
        val list = show(list(20))
        val before = compose.onNodeWithText("Row 2").top()

        scroll(list, SCROLL_TO, "1 true Row 1 MakeVisible")

        assertEquals(before, compose.onNodeWithText("Row 2").top(), 0f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_TO to "1"), answers)
    }

    @Test
    fun rowBelowTheScreen_comesInAtTheBottomWithMakeVisible() {
        val list = show(list(20))

        scroll(list, SCROLL_TO, "1 true Row 11 MakeVisible")

        compose.onNodeWithText("Row 12").assertIsDisplayed()
        assertTrue("${middle("Row 12")}", middle("Row 12") > 280)
    }

    @Test
    fun rowBehindTheLastOne_isTheLastOne() {
        val list = show(list(20))

        scroll(list, SCROLL_TO, "1 true Row 900 Start")

        compose.onNodeWithText("Row 20").assertIsDisplayed()
    }

    @Test
    fun headersAndFooters_areNotCounted() {
        val list = show(
            node("List", node("Section", header("First"), row(1), row(2)), node("Section", header("Second"), *(3..20).map { row(it) }.toTypedArray())),
        )

        scroll(list, SCROLL_TO, "1 false Row 9 Center")

        assertEquals(227f, middle("Row 10"), 3f)
    }

    @Test
    fun withoutAnimation_itIsThereAtOnce() {
        compose.mainClock.autoAdvance = false
        val list = show(list(20))
        compose.mainClock.advanceTimeBy(500)

        request(list, SCROLL_TO, "1 false Row 11 Center")
        repeat(4) { compose.mainClock.advanceTimeByFrame() }

        assertEquals(227f, middle("Row 12"), 3f)
    }

    @Test
    fun withAnimation_itGoesThereSmoothly() {
        compose.mainClock.autoAdvance = false
        val list = show(list(20))
        compose.mainClock.advanceTimeBy(500)
        val places = mutableListOf(compose.onNodeWithText("Row 4").top())

        request(list, SCROLL_TO, "1 true Row 3 Center")
        while (answers.isEmpty() && places.size < 100) {
            compose.mainClock.advanceTimeByFrame()
            places += compose.onNodeWithText("Row 4").top()
        }

        val steps = places.zipWithNext { before, after -> before - after }
        assertTrue("$places", steps.all { it in -1f..40f } && steps.count { it > 0 } > 15)
        assertEquals(227f, middle("Row 4"), 3f)
    }

    @Test
    fun startAndEnd_reachTheTitleAndTheFooter() {
        val list = show(node("List", node("Section", header("Walks"), *(1..20).map { row(it) }.toTypedArray(), footer("All of them"))))
        val top = compose.onNodeWithText("Walks").top()

        scroll(list, SCROLL_TO, "1 true End")
        compose.onNodeWithText("All of them").assertIsDisplayed()

        scroll(list, SCROLL_TO, "2 true Start")
        assertEquals(top, compose.onNodeWithText("Walks").top(), 2f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_TO to "1", SCROLLED_TO to "2"), answers)
    }

    @Test
    fun itemOfAVirtualize_isScrolledToBeforeItsContentIsThere() {
        val virtualize = virtualize("1-1000", 1..10)
        val list = show(node("List", header("Walks"), virtualize))

        request(list, SCROLL_TO, "1 true Item 700 Start", virtualize)
        // C# sends the rows that it hears of.
        compose.waitUntil(5000) { lastRange().let { (first, last) -> 699 in first..last } }
        compose.runOnIdle { virtualize.children.addAll((680..720).map { item(it, isHigh = it % 2 == 0) }) }
        compose.waitForIdle()

        compose.waitUntil(5000) { answers.isNotEmpty() }
        compose.onNodeWithText("Walk 700").assertIsDisplayed()
        assertTrue("${compose.onNodeWithText("Walk 700").top()}", compose.onNodeWithText("Walk 700").top() in 30f..110f)
    }

    @Test
    fun controlInARow_bringsItsRow() {
        val label = label("Result")
        show(node("List", *(1..15).map { row(it) }.toTypedArray(), node("VStack", label("Details"), label), row(16), row(17), row(18), row(19)))

        scroll(findContainer(label), SCROLL_INTO_VIEW, "1 true Center", label)

        compose.onNodeWithText("Result").assertIsDisplayed()
        assertEquals(227f, (middle("Details") + middle("Result")) / 2, 6f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_INTO_VIEW to "1"), answers)
    }

    @Test
    fun controlInAScrollView_isScrolledTo() {
        val label = label("Label 30")
        show(node("ScrollView", node("VStack", *(1..29).map { label("Label $it") }.toTypedArray(), label, *(31..60).map { label("Label $it") }.toTypedArray())))

        scroll(findContainer(label), SCROLL_INTO_VIEW, "1 true Center", label)
        assertEquals(227f, middle("Label 30"), 2f)

        val first = findText("Label 1")
        scroll(findContainer(first), SCROLL_INTO_VIEW, "2 false Center", first)
        compose.onNodeWithText("Label 1").assertIsDisplayed()
        assertTrue("${middle("Label 1")}", middle("Label 1") < 200)
    }

    @Test
    fun controlInAScrollView_isThereAtOnce() {
        val label = label("Label 30")
        show(node("ScrollView", node("VStack", *(1..29).map { label("Label $it") }.toTypedArray(), label, *(31..60).map { label("Label $it") }.toTypedArray())))

        scroll(findContainer(label), SCROLL_INTO_VIEW, "1 false Center", label)
        assertEquals(227f, middle("Label 30"), 2f)

        val other = findText("Label 20")
        scroll(findContainer(other), SCROLL_INTO_VIEW, "2 false Center", other)
        assertEquals(227f, middle("Label 20"), 2f)
    }

    @Test
    fun scrollViewToItsEndAndStart() {
        val view = show(node("ScrollView", node("VStack", *(1..60).map { label("Label $it") }.toTypedArray())))
        val start = middle("Label 1")

        scroll(view, SCROLL_TO, "1 true End")
        compose.onNodeWithText("Label 60").assertIsDisplayed()

        scroll(view, SCROLL_TO, "2 false Start")
        assertEquals(start, middle("Label 1"), 0f)
    }

    @Test
    fun pageThatDoesNotScroll_answersAtOnce() {
        val label = label("Result")
        show(label)

        scroll(findContainer(label), SCROLL_INTO_VIEW, "1 true Center", label)

        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_INTO_VIEW to "1"), answers)
    }

    @Test
    fun pageThatIsTooHigh_scrollsToAControl() {
        val label = label("Label 30")
        show(node("VStack", *(1..29).map { label("Label $it") }.toTypedArray(), label, *(31..60).map { label("Label $it") }.toTypedArray()))

        scroll(findContainer(label), SCROLL_INTO_VIEW, "1 true Center", label)

        assertEquals(227f, middle("Label 30"), 2f)
    }

    @Test
    fun hiddenControl_isAnsweredWithoutScrolling() {
        val label = label("Hidden").also { it.attributes["IsVisible"] = "false" }
        show(node("ScrollView", node("VStack", *(1..60).map { label("Label $it") }.toTypedArray(), label)))
        val before = middle("Label 1")

        request(findContainer(label), SCROLL_INTO_VIEW, "1 true Center", label)
        compose.mainClock.advanceTimeBy(3000)
        compose.waitForIdle()

        assertEquals(before, middle("Label 1"), 0f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_INTO_VIEW to "1"), answers)
    }

    @Test
    fun newerRequest_takesOverAndBothAreAnswered() {
        val list = show(list(30))

        compose.runOnIdle {
            list.scrollRequests += ScrollRequest(list, SCROLL_TO, "1 true End")
            list.scrollRequests += ScrollRequest(list, SCROLL_TO, "2 true Row 9 Center")
        }
        compose.waitForIdle()

        assertEquals(227f, middle("Row 10"), 3f)
        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_TO to "1", SCROLLED_TO to "2"), answers)
    }

    @Test
    fun finger_takesOver() {
        val list = show(list(60))
        compose.mainClock.autoAdvance = false
        request(list, SCROLL_TO, "1 true Row 11 Center")
        compose.mainClock.advanceTimeBy(150)

        compose.onRoot().performTouchInput {
            down(center)
            repeat(5) { moveBy(androidx.compose.ui.geometry.Offset(0f, 20f)) }
        }
        repeat(3) { compose.mainClock.advanceTimeByFrame() }

        assertEquals(listOf<Pair<Long, String?>>(SCROLLED_TO to "1"), answers)
        compose.onRoot().performTouchInput { up() }
        compose.mainClock.autoAdvance = true
        compose.waitForIdle()
        assertTrue(compose.onAllNodesWithText("Row 12").fetchSemanticsNodes().isEmpty() || middle("Row 12") > 240)
    }

    @Test
    fun listThatStartsAtItsEnd_showsItsLastRow() {
        show(list(20, startsAtEnd = true))

        compose.onNodeWithText("Row 20").assertIsDisplayed()
        compose.onNode(hasScrollToIndexAction()).performTouchInput { swipeDown() }
        compose.waitForIdle()
        compose.onAllNodesWithText("Row 20").fetchSemanticsNodes().let { assertTrue(it.isEmpty() || it[0].boundsInRoot.top > 400) }
    }

    @Test
    fun shortListThatStartsAtItsEnd_isAtTheTop() {
        val list = show(list(1))
        val top = compose.onNodeWithText("Row 1").top()

        compose.runOnIdle { list.attributes["StartsAtEnd"] = "true" }
        assertEquals(top, compose.onNodeWithText("Row 1").top(), 1f)
    }

    @Test
    fun rowThatComesAtTheEnd_showsWhereTheListIsAtItsEnd() {
        val list = show(list(20, startsAtEnd = true))
        val end = bottom("Row 20")

        compose.runOnIdle { list.append(row(21)) }

        compose.onNodeWithText("Row 21").assertIsDisplayed()
        assertEquals(end, bottom("Row 21"), 3f)
    }

    @Test
    fun rowThatGrowsAtTheEnd_staysOnTheScreen() {
        val list = show(list(20, startsAtEnd = true))
        val end = bottom("Row 20")

        compose.runOnIdle { list.children.last().attributes["Text"] = "Row 20 has got much more text than it had, and so some more lines" }
        compose.waitForIdle()

        assertEquals(end, bottom("Row 20 has got much more text than it had, and so some more lines"), 3f)
    }

    @Test
    fun rowThatComesAtTheEnd_leavesAListThatTheUserHasScrolledAway() {
        val list = show(list(20, startsAtEnd = true))
        compose.onNode(hasScrollToIndexAction()).performScrollToIndex(5)
        compose.waitForIdle()
        val before = middle("Row 6")

        compose.runOnIdle { list.append(row(21)) }

        assertEquals(before, middle("Row 6"), 1f)
    }

    @Test
    fun pageThatScrollsAListAway_leavesItThere() {
        val list = show(list(20, startsAtEnd = true))

        scroll(list, SCROLL_TO, "1 false Start")
        compose.runOnIdle { list.append(row(21)) }

        compose.onNodeWithText("Row 1").assertIsDisplayed()
    }

    @Test
    fun rowsThatComeLater_showFromTheirEnd() {
        val list = show(list(0, startsAtEnd = true))

        compose.runOnIdle { (1..20).forEach { list.append(row(it)) } }

        compose.onNodeWithText("Row 20").assertIsDisplayed()
    }

    @Test
    fun scrollViewThatStartsAtItsEnd_followsWhatComes() {
        val stack = node("VStack", *(1..60).map { label("Label $it") }.toTypedArray())
        show(node("ScrollView", stack, attributes = mapOf("StartsAtEnd" to "true")))
        val end = middle("Label 60")

        compose.runOnIdle { stack.append(label("Label 61")) }
        compose.waitForIdle()

        assertEquals(end, middle("Label 61"), 1f)
    }

    // As a page that is covered: the list isn't there, and the request waits.
    @Test
    fun requestBeforeTheListIsThere_isDoneOnceItIs() {
        val list = list(20)
        list.scrollRequests += ScrollRequest(list, SCROLL_TO, "1 true Row 11 Center")

        show(list)

        compose.waitForIdle()
        assertEquals(227f, middle("Row 12"), 3f)
    }

    private fun scroll(container: UiNode, attribute: String, value: String, node: UiNode = container) {
        request(container, attribute, value, node)
        compose.waitForIdle()
    }

    private fun request(container: UiNode, attribute: String, value: String, node: UiNode = container) {
        compose.runOnUiThread { container.scrollRequests += ScrollRequest(node, attribute, value) }
    }

    private fun findContainer(node: UiNode): UiNode = generateSequence(node.parent) { it.parent }.first { it.type in setOf("List", "ScrollView", "Page") }

    private lateinit var root: UiNode

    private fun findText(text: String): UiNode {
        fun find(node: UiNode): UiNode? = if (node.children.any { it.text == text }) node else node.children.firstNotNullOfOrNull(::find)
        return find(root)!!
    }

    private fun lastRange(): Pair<Int, Int> = ranges.lastOrNull()?.split(' ')?.map { it.toInt() }?.let { (first, last) -> first to last } ?: (0 to 0)

    private fun SemanticsNodeInteraction.top() = fetchSemanticsNode().drawnBounds.top

    private fun middle(text: String) = compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds.center.y

    private fun bottom(text: String) = compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds.bottom

    private fun show(content: UiNode): UiNode {
        root = node("#root", node("NavigationStack", node("Page", content, attributes = mapOf("Route" to "/"))))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, value ->
                when (handler) {
                    RANGE -> ranges += value
                    SCROLLED_TO, SCROLLED_INTO_VIEW -> answers += handler to value
                }
            })
        }
        compose.waitForIdle()
        return content
    }

    private fun list(rows: Int, startsAtEnd: Boolean = false) =
        node("List", *(1..rows).map { row(it) }.toTypedArray(), attributes = if (startsAtEnd) mapOf("StartsAtEnd" to "true") else emptyMap())

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode, attributes: Map<String, String> = emptyMap()) =
        UiNode(nextId++, type).also { node ->
            children.forEach { node.append(it) }
            node.attributes.putAll(attributes)
            node.events["scrolledto"] = SCROLLED_TO
            node.events["scrolledintoview"] = SCROLLED_INTO_VIEW
        }

    private fun UiNode.append(child: UiNode) {
        child.parent = this
        children += child
    }

    private fun virtualize(ids: String, rendered: IntRange) =
        node("Virtualize", *rendered.map { item(it) }.toTypedArray(), attributes = mapOf("ItemIds" to ids)).also { it.events["range"] = RANGE }

    private fun item(id: Int, isHigh: Boolean = false) =
        node("VirtualizeItem", node("NavigationLink", attributes = mapOf("Text" to "Walk $id") + if (isHigh) mapOf("Value" to "Two lines") else emptyMap()), attributes = mapOf("ItemId" to "$id"))

    private fun row(number: Int) = node("NavigationLink", attributes = mapOf("Text" to "Row $number"))

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun header(text: String) = node("SectionHeader", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun footer(text: String) = node("SectionFooter", node(UiNode.TEXT_TYPE).also { it.text = text })

    private companion object {
        const val RANGE = 8L
        const val SCROLLED_TO = 9L
        const val SCROLLED_INTO_VIEW = 10L
    }
}
