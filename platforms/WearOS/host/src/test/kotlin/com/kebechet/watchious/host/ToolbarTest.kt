package com.kebechet.watchious.host

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class ToolbarTest {
    @get:Rule
    val compose = createComposeRule()

    private val clicked = mutableListOf<String>()
    private val handlers = mutableListOf<String>()

    @Test
    fun primary_onAPageThatDoesNotScroll_isShown() {
        show(node("VStack", label("Row")), item("Add"))

        compose.onNodeWithText("Add").assertIsDisplayed().performClick()

        compose.runOnIdle { assertEquals(listOf("Add"), clicked) }
    }

    @Test
    fun primary_ofAList_isShown() {
        show(node("List", label("Row")), item("Add"))

        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    // https://github.com/Kebechet/Watchious/issues/227
    @Test
    fun primary_ofAShortScrollView_isShown() {
        show(node("ScrollView", label("Row")), item("Add"))

        compose.onNodeWithText("Add").assertIsDisplayed().performClick()

        compose.runOnIdle { assertEquals(listOf("Add"), clicked) }
    }

    @Test
    fun primary_ofALongScrollView_isShownAtItsEnd() {
        val rows = Array(20) { label("Row $it") }
        show(node("ScrollView", *rows), item("Add"))

        compose.onNodeWithText("Add").assertIsNotDisplayed()
        repeat(5) { compose.onRoot().performTouchInput { swipeUp() } }

        compose.onNodeWithText("Row 19").assertIsDisplayed()
        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    @Test
    fun primary_ofAScrollViewThatGrows_isHidden() {
        val rows = node("VStack", label("Row"))
        show(node("ScrollView", rows), item("Add"))

        compose.onNodeWithText("Add").assertIsDisplayed()
        compose.runOnIdle { rows.children.addAll(List(20) { label("Row $it") }) }

        compose.onNodeWithText("Add").assertIsNotDisplayed()
    }

    @Test
    fun topItems_areTheFirstRowOfAList() {
        show(node("List", label("Row")), item("Search", "TopTrailing", "Search"), item("Settings", "TopLeading", "Settings"))

        val settings = compose.onNodeWithContentDescription("Settings").assertIsDisplayed().getBoundsInRoot()
        val search = compose.onNodeWithContentDescription("Search").assertIsDisplayed().getBoundsInRoot()
        val row = compose.onNodeWithText("Row").assertIsDisplayed().getBoundsInRoot()
        assertTrue("$settings is before $search", settings.right <= search.left && settings.top == search.top)
        assertTrue("$settings is above $row", settings.bottom <= row.top)
        compose.onNodeWithContentDescription("Settings").performClick()
        compose.runOnIdle { assertEquals(listOf("Settings"), clicked) }
    }

    @Test
    fun bottomItems_areTheLastRowOfAList() {
        val rows = Array(20) { label("Row $it") }
        show(node("List", *rows), item("Less", "Bottom"), item("More", "Bottom"), item("Add"))

        compose.onNodeWithText("Less").assertDoesNotExist()
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText("Less"))

        compose.onNodeWithText("Less").assertIsDisplayed()
        compose.onNodeWithText("More").assertIsDisplayed().performClick()
        compose.runOnIdle { assertEquals(listOf("More"), clicked) }
    }

    @Test
    fun items_ofAPageThatDoesNotScroll_areAroundItsContent() {
        show(node("VStack", label("Row")), item("Settings", "TopLeading", "Settings"), item("Less", "Bottom"))

        val top = compose.onNodeWithContentDescription("Settings").assertIsDisplayed().getBoundsInRoot()
        val row = compose.onNodeWithText("Row").assertIsDisplayed().getBoundsInRoot()
        val bottom = compose.onNodeWithText("Less").assertIsDisplayed().getBoundsInRoot()
        assertTrue("$top is above $row, which is above $bottom", top.bottom <= row.top && row.bottom <= bottom.top)
    }

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun items_ofASmallPageThatDoesNotScroll_leaveRoomForItsContent() {
        show(node("VStack", label("12:30"), label("In zone 3")), item("Settings", "TopLeading", "Settings"), item("Finish"))

        val row = compose.onNodeWithText("In zone 3").assertIsDisplayed().getBoundsInRoot()
        val button = compose.onNodeWithText("Finish").assertIsDisplayed().getBoundsInRoot()
        assertTrue("$row is above $button", row.bottom <= button.top)
    }

    @Test
    fun items_ofAScrollView_areAroundItsContent() {
        show(node("ScrollView", label("Row")), item("Settings", "TopLeading", "Settings"), item("Less", "Bottom"))

        val top = compose.onNodeWithContentDescription("Settings").assertIsDisplayed().getBoundsInRoot()
        val row = compose.onNodeWithText("Row").assertIsDisplayed().getBoundsInRoot()
        val bottom = compose.onNodeWithText("Less").assertIsDisplayed().getBoundsInRoot()
        assertTrue("$top is above $row, which is above $bottom", top.bottom <= row.top && row.bottom <= bottom.top)
    }

    @Test
    fun furtherItemsOfAPlace_areAtTheBottom() {
        val content = node("VStack", label("Row"))
        val toolbar = node("Page", content, item("One", "TopLeading"), item("Two", "TopLeading"), item("Three"), item("Four")).screenEdges().toolbar

        assertEquals("Three", toolbar.primary?.node?.attribute("Text"))
        assertEquals(listOf("One"), toolbar.top.map { it.node.attribute("Text") })
        assertEquals(listOf("Two", "Four"), toolbar.bottom.map { it.node.attribute("Text") })
    }

    @Test
    fun item_inADisabledControl_isDisabled() {
        val section = node("Section", label("Row"), item("Add"), item("Less", "Bottom"))
        section.attributes["IsEnabled"] = "false"
        show(node("List", section), item("Settings", "TopLeading", "Settings"))

        compose.onNodeWithText("Add").assertIsNotEnabled()
        compose.onNodeWithText("Less").assertIsNotEnabled()
        compose.onNodeWithContentDescription("Settings").assertIsEnabled()
    }

    @Test
    fun item_thatIsInvisible_isNotShown() {
        val hidden = node("VStack", item("Add"))
        hidden.attributes["IsVisible"] = "false"
        show(node("List", label("Row")), hidden)

        compose.onNodeWithText("Add").assertDoesNotExist()
        compose.runOnIdle { hidden.attributes.remove("IsVisible") }

        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    private fun show(vararg content: UiNode) {
        val page = node("Page", *content)
        page.attributes["Route"] = "/"
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> clicked += handlers[handler.toInt()] })
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun item(text: String, placement: String? = null, icon: String? = null) = node("ToolbarItem").also {
        it.attributes["Text"] = text
        placement?.let { value -> it.attributes["Placement"] = value }
        icon?.let { value -> it.attributes["Icon"] = value }
        it.events["click"] = handlers.size.toLong()
        handlers += text
    }
}
