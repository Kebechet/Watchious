package com.kebechet.watchious.host

import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasScrollToIndexAction
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performScrollToIndex
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class VirtualRowsTest {
    @get:Rule
    val compose = createComposeRule()

    private val ranges = mutableListOf<String?>()

    @Test
    fun ids_areReadFromTheirRanges() {
        assertArrayEquals(intArrayOf(8, 9, 10, 1, 2, 5), parseIds("8-10,1-2,5"))
        assertArrayEquals(intArrayOf(7), parseIds("7"))
        assertArrayEquals(intArrayOf(), parseIds(""))
    }

    @Test
    fun rowsOnTheScreen_areToldFromTheFirstItem() {
        show(node("List", header("Walks"), virtualize("1-1000", 1..10)))

        compose.onNodeWithText("Walk 1").assertIsDisplayed()
        val (first, last) = lastRange()
        assertEquals(0, first)
        assertTrue("$last", last in 1..6)
    }

    @Test
    fun rowsThatArentThereYet_haveAPlaceAndAreAskedFor() {
        show(node("List", virtualize("1-1000", 1..10)))

        scrollTo(500)

        val (first, last) = lastRange()
        assertTrue("$first $last", first in 495..500 && last in 500..505)
    }

    @Test
    fun rowThatComesLater_takesThePlaceOfTheMissingOne() {
        val virtualize = virtualize("1-1000", 1..10)
        show(node("List", virtualize))
        scrollTo(500)
        val asked = lastRange()

        compose.runOnIdle { virtualize.children.addAll((490..515).map { item(it) }) }

        compose.onNodeWithText("Walk 501").assertIsDisplayed()
        compose.runOnIdle { assertEquals(asked, lastRange()) }
    }

    @Test
    fun itemsThatComeAbove_leaveAScrolledListWhereItIsAndAreTold() {
        val virtualize = virtualize("1-1000", 1..30)
        show(node("List", virtualize))
        scrollTo(20)
        val before = lastRange()
        val top = compose.onNodeWithText("Walk 21").top()

        compose.runOnIdle {
            ranges.clear()
            virtualize.attributes["ItemIds"] = "1001-1005,1-1000"
        }
        compose.waitForIdle()

        assertEquals(top, compose.onNodeWithText("Walk 21").top(), 1f)
        assertEquals(listOf<String?>("${before.first + 5} ${before.second + 5}"), ranges)
    }

    @Test
    fun itemThatComesAboveAtTheTop_shows() {
        val virtualize = virtualize("1-1000", 1..10)
        show(node("List", header("Walks"), virtualize))

        compose.runOnIdle {
            virtualize.children.add(0, item(1001))
            virtualize.attributes["ItemIds"] = "1001,1-1000"
        }

        compose.onNodeWithText("Walks").assertIsDisplayed()
        compose.onNodeWithText("Walk 1001").assertIsDisplayed()
    }

    @Test
    fun severalControlsOfAnItem_areOneRow() {
        val item = item(1)
        item.children += link("More")
        show(node("List", virtualize("1", IntRange.EMPTY).also { it.children += item }))

        compose.onNodeWithText("Walk 1").assertIsDisplayed()
        compose.onNodeWithText("More").assertIsDisplayed()
        assertTrue(compose.onNodeWithText("More").top() > compose.onNodeWithText("Walk 1").top())
    }

    @Test
    fun rowsOfADisabledSection_areDisabled() {
        show(node("List", node("Section", virtualize("1-3", 1..3), attributes = mapOf("IsEnabled" to "false"))))

        compose.onNodeWithText("Walk 1").assertIsNotEnabled()
    }

    @Test
    fun outsideAList_allRowsAreAskedFor() {
        show(node("ScrollView", node("VStack", virtualize("1-40", 1..10))))

        compose.runOnIdle { assertEquals(listOf<String?>("0 39"), ranges) }
    }

    @Test
    fun scrollingByHand_tellsTheRows() {
        show(node("List", virtualize("1-1000", 1..20)))
        val before = lastRange()

        compose.onNode(hasScrollToIndexAction()).performTouchInput { swipeUp() }
        compose.waitForIdle()

        assertTrue("$before ${lastRange()}", lastRange().first > before.first)
    }

    private fun scrollTo(index: Int) {
        compose.onNode(hasScrollToIndexAction()).performScrollToIndex(index)
        compose.waitForIdle()
    }

    private fun lastRange(): Pair<Int, Int> = compose.runOnIdle {
        val (first, last) = ranges.last()!!.split(' ').map { it.toInt() }
        first to last
    }

    private fun SemanticsNodeInteraction.top() = fetchSemanticsNode().boundsInRoot.top

    private fun show(content: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", content, attributes = mapOf("Route" to "/"))))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, value -> if (handler == RANGE) ranges += value })
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode, attributes: Map<String, String> = emptyMap()) =
        UiNode(nextId++, type).also {
            it.children.addAll(children)
            it.attributes.putAll(attributes)
        }

    private fun virtualize(ids: String, rendered: IntRange) =
        node("Virtualize", *rendered.map { item(it) }.toTypedArray(), attributes = mapOf("ItemIds" to ids)).also { it.events["range"] = RANGE }

    private fun item(id: Int) = node("VirtualizeItem", link("Walk $id"), attributes = mapOf("ItemId" to "$id"))

    private fun link(text: String) = node("NavigationLink", attributes = mapOf("Text" to text)).also { it.events["click"] = CLICK }

    private fun header(text: String) = node("SectionHeader", node(UiNode.TEXT_TYPE).also { it.text = text })

    private companion object {
        const val CLICK = 7L
        const val RANGE = 8L
    }
}
