package com.kebechet.watchious.host

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// SwipeView (https://github.com/Kebechet/Watchious/issues/129).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class SwipeActionsTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun shortSwipe_showsTheActions() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))
        compose.onNodeWithContentDescription("Delete").assertDoesNotExist()

        swipeLeft("Milk", SHORT)

        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()
        compose.onNodeWithContentDescription("Done").assertIsDisplayed()
        // The first one is at the edge.
        assertTrue(left("Delete") > left("Done"))
        assertSent()
    }

    @Test
    fun tapOnAnAction_runsItAndCoversTheRowAgain() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))

        listOf("Delete", "Done").forEach { action ->
            swipeLeft("Milk", SHORT)
            compose.onNodeWithContentDescription(action).performClick()
            compose.waitForIdle()

            assertEquals(action, sent.last())
            assertEquals(restingPlace, left("Milk"), 1f)
        }

        assertSent("Delete", "Done")
    }

    @Test
    fun swipeAcrossTheRow_runsTheFirstAction() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))

        swipeLeft("Milk", LONG)

        assertSent("Delete")
        assertEquals(restingPlace, left("Milk"), 1f)
    }

    @Test
    fun rowThatThePageRemoves_goesAndTheNextOneMovesUp() {
        val list = show(row("Milk", right = listOf(delete())), row("Eggs", right = listOf(delete())))
        val top = top("Milk")
        val eggs = top("Eggs")
        onDispatch = { list.children.removeAt(0) }

        swipeLeft("Milk", SHORT)
        compose.onNodeWithContentDescription("Delete").performClick()
        compose.waitForIdle()

        compose.onNodeWithText("Milk").assertDoesNotExist()
        assertTrue("${top("Eggs")} $eggs $top", top("Eggs") < eggs)
    }

    @Test
    fun tapOnTheRow_isStillTheRows() {
        show(row("Milk", right = listOf(delete())))

        compose.onNodeWithText("Milk").performClick()

        assertSent("Milk")
    }

    @Test
    fun scrolling_coversTheRow() {
        show(row("Milk", right = listOf(delete())), *(1..12).map { row("Row $it.", right = emptyList()) }.toTypedArray())
        swipeLeft("Milk", SHORT)
        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()

        compose.onRoot().performTouchInput { swipe(Offset(60f, 330f), Offset(60f, 270f), durationMillis = 300) }
        compose.waitForIdle()

        assertInTheMiddle("Milk")
        assertSent()
    }

    // The list stands still again before the row is covered.
    @Test
    fun shortScroll_coversTheRow() {
        show(row("Milk", right = listOf(delete())), *(1..12).map { row("Row $it.", right = emptyList()) }.toTypedArray())
        swipeLeft("Milk", SHORT)
        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()

        compose.onRoot().performTouchInput {
            down(Offset(60f, 330f))
            moveTo(Offset(60f, 270f))
            advanceEventTime(80)
            up()
        }
        compose.waitForIdle()

        assertInTheMiddle("Milk")
    }

    @Test
    fun fingerThatRestedBeforeItIsLifted_opensOnlyARowThatIsHalfOpen() {
        show(row("Milk", right = listOf(delete())))

        swipeLeftAndRest("Milk", steps = 6)
        assertInTheMiddle("Milk")

        swipeLeftAndRest("Milk", steps = 14)
        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun onlyVisibleActions_areThere() {
        val delete = delete()
        val view = row("Milk", right = listOf(delete, done()))
        show(view)

        compose.runOnIdle { delete.attributes["IsVisible"] = "false" }

        swipeLeft("Milk", LONG)
        assertSent("Done")

        compose.runOnIdle { view.children.removeAt(0) }
        assertTrue(spokenActions("Milk").isEmpty())
    }

    @Test
    fun disabledRow_hasNoActions() {
        val view = row("Milk", right = listOf(delete()))
        show(node("Section", "IsEnabled" to "false").also { it.children += view })

        swipeLeft("Milk", LONG)

        assertSent()
        assertTrue(spokenActions("Milk").isEmpty())
    }

    @Test
    fun talkBack_offersTheActionsOfTheRow() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))

        assertEquals(listOf("Delete", "Done"), spokenActions("Milk").map { it.label })
        compose.runOnIdle { spokenActions("Milk").last().action() }

        assertSent("Done")
    }

    @Test
    fun actionWithoutAnIcon_showsItsText() {
        show(row("Milk", right = listOf(action("Move", icon = null))))

        swipeLeft("Milk", SHORT)

        compose.onNodeWithText("Move").assertIsDisplayed()
    }

    @Test
    fun action_isFoundByItsAutomationId() {
        show(row("Milk", right = listOf(delete().also { it.attributes["AutomationId"] = "delete-milk" })))

        swipeLeft("Milk", SHORT)
        compose.onNodeWithTag("delete-milk").performClick()
        compose.waitForIdle()

        assertSent("Delete")
    }

    @Test
    fun rowsOfAVirtualize_haveTheirActions() {
        val items = listOf("Milk", "Eggs", "Bread").mapIndexed { id, text ->
            node("VirtualizeItem", "ItemId" to "$id").also { it.children += row(text, right = listOf(action("Delete $text", "Delete"))) }
        }
        show(node("Virtualize", "ItemIds" to "0-2").also { it.children += items })

        swipeLeft("Eggs", LONG)

        assertSent("Delete Eggs")
    }

    @Test
    fun outsideAList_theRowIsThereWithoutActions() {
        showPages(node("VStack").also { it.children += row("Milk", right = listOf(delete())) })

        swipeLeft("Milk", LONG)

        compose.onNodeWithText("Milk").assertIsDisplayed()
        assertFalse("Delete" in sent)
    }

    @Test
    fun swipeToTheRight_goesBack() {
        val list = node("List").also { it.children += row("Milk", right = listOf(delete()), left = listOf(done())) }
        showPages(node("Label"), list)

        swipeRight("Milk", 0.4f)

        assertSent("back")
    }

    @Test
    fun swipeToTheRight_coversAnOpenRowAndDoesNotGoBack() {
        val list = node("List").also { it.children += row("Milk", right = listOf(delete()), left = listOf(done())) }
        showPages(node("Label"), list)
        restingPlace = left("Milk")
        swipeLeft("Milk", SHORT)
        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()

        swipeRight("Milk", 0.1f)

        assertSent()
        assertEquals(restingPlace, left("Milk"), 1f)
    }

    // A fast one that is let go early, as Material's own.
    @Test
    fun flingToTheLeft_showsTheActions() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))

        compose.onNodeWithText("Milk").performTouchInput { swipe(Offset(right - 20f, centerY), Offset(right - 130f, centerY), durationMillis = 150) }
        compose.waitForIdle()

        compose.onNodeWithContentDescription("Delete").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun shortDrag_letsTheRowGoBack() {
        show(row("Milk", right = listOf(delete()), left = listOf(done())))

        swipeLeft("Milk", 80f)

        assertSent()
        assertEquals(restingPlace, left("Milk"), 1f)
    }

    // Wear OS goes back on a swipe to the right in every language, so the actions stay on the right side.
    @Test
    fun rightToLeftLanguage_hasTheActionsOnTheRightToo() {
        val list = node("List").also { it.children += row("Milk", right = listOf(delete()), left = listOf(done())) }
        showPages(node("Label"), list, flowDirection = "RightToLeft")

        swipeLeft("Milk", SHORT)
        assertTrue(left("Delete") > left("Done"))
        assertTrue(left("Done") > left("Milk"))
        compose.onNodeWithContentDescription("Done").performClick()
        compose.waitForIdle()
        swipeRight("Milk", 0.3f)

        assertSent("Done", "back")
    }

    private var onDispatch = {}

    // Of the first row's text.
    private var restingPlace = 0f

    private fun swipeLeft(text: String, distance: Float) {
        compose.onNodeWithText(text).performTouchInput { swipe(Offset(right - 20f, centerY), Offset(right - 20f - distance, centerY), durationMillis = 600) }
        compose.waitForIdle()
    }

    private fun swipeLeftAndRest(text: String, steps: Int) {
        compose.onNodeWithText(text).performTouchInput {
            down(Offset(right - 20f, centerY))
            repeat(steps) { moveBy(Offset(-12f, 0f), delayMillis = 10) }
            advanceEventTime(300)
            up()
        }
        compose.waitForIdle()
    }

    // From a part of the screen's width on.
    private fun swipeRight(text: String, start: Float) {
        val y = compose.onNodeWithText(text).fetchSemanticsNode().boundsInRoot.center.y
        compose.onRoot().performTouchInput { swipe(Offset(width * start, y), Offset(width - 10f, y), durationMillis = 300) }
        compose.waitForIdle()
    }

    // A covered row, whose width depends on where it is on the round screen.
    private fun assertInTheMiddle(text: String) {
        val row = compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds
        assertEquals(compose.onRoot().fetchSemanticsNode().size.width / 2f, row.center.x, 0.6f)
    }

    private fun left(text: String): Float = compose.onNode(hasText(text) or hasContentDescription(text)).fetchSemanticsNode().positionInRoot.x

    private fun top(text: String): Float = compose.onNodeWithText(text).fetchSemanticsNode().positionInRoot.y

    private fun spokenActions(text: String): List<CustomAccessibilityAction> =
        compose.onNodeWithText(text).fetchSemanticsNode().config.getOrElse(SemanticsActions.CustomActions) { emptyList() }

    private fun assertSent(vararg names: String) = compose.runOnIdle { assertEquals(names.toList(), sent) }

    private fun show(vararg rows: UiNode): UiNode {
        val list = node("List").also { it.children += rows }
        showPages(list)
        restingPlace = left("Milk")
        return list
    }

    private fun showPages(vararg contents: UiNode, flowDirection: String? = null) {
        val navigation = node("NavigationStack").also {
            if (flowDirection != null) {
                it.attributes["FlowDirection"] = flowDirection
            }
            it.children += contents.map { content -> node("Page", "Route" to "/${content.id}").also { page -> page.children += content } }
            it.events["back"] = event("back")
        }
        val root = node("#root").also { it.children += navigation }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ ->
                sent += events[handler.toInt()]
                onDispatch()
            })
        }
        compose.waitForIdle()
    }

    private val events = mutableListOf<String>()

    private fun event(name: String): Long {
        events += name
        return events.size - 1L
    }

    private var lastId = 0

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode = UiNode(lastId++, type).also { it.attributes.putAll(attributes) }

    private fun row(text: String, right: List<UiNode>, left: List<UiNode> = emptyList()): UiNode = node("SwipeView").also { view ->
        view.children += node("RightItems").also { it.children += right }
        if (left.isNotEmpty()) {
            view.children += node("LeftItems").also { it.children += left }
        }
        view.children += node("Button", "Text" to text).also { it.events["click"] = event(text) }
    }

    private fun delete() = action("Delete", "Delete").also { it.attributes["IsDestructive"] = "true" }

    private fun done() = action("Done", "Checkmark")

    private fun action(text: String, icon: String?): UiNode = node("SwipeItem", "Text" to text).also {
        if (icon != null) {
            it.attributes["Icon"] = icon
        }
        it.events["click"] = event(text)
    }

    private companion object {
        const val SHORT = 200f
        const val LONG = 330f
    }
}
