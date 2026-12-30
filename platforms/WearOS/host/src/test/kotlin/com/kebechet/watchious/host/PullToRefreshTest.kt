package com.kebechet.watchious.host

import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasProgressBarRangeInfo
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// A List with a Refreshing (https://github.com/Kebechet/Watchious/issues/129). The finger has to go 68 dp, which are 136 pixels.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class PullToRefreshTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun pull_showsTheSpinnerUntilTheRowsAreLoaded() {
        val list = list()
        show(list)

        swipeDown(220f)

        assertSent("refreshing")
        assertEquals(1, spinners())
        assertEquals(136f, spinnerBounds().bottom + 24f, 2f)

        change(list, "Refreshes", "1")
        assertEquals(0, spinners())
    }

    @Test
    fun pull_worksAgain() {
        val list = list()
        show(list)

        swipeDown(220f)
        change(list, "Refreshes", "1")
        swipeDown(220f)

        assertSent("refreshing", "refreshing")
        assertEquals(1, spinners())
    }

    @Test
    fun shortPull_doesNothing() {
        show(list())

        swipeDown(110f)

        assertSent()
        assertEquals(0, spinners())
    }

    @Test
    fun fingerThatGoesBackUp_doesNothing() {
        show(list())

        val start = bounds("Row 1").center
        compose.onRoot().performTouchInput {
            down(start)
            repeat(22) { moveBy(Offset(0f, 10f)) }
            repeat(15) { moveBy(Offset(0f, -10f)) }
            up()
        }
        compose.waitForIdle()

        assertSent()
        assertEquals(0, spinners())
    }

    @Test
    fun listThatIsScrolled_scrollsBackFirst() {
        show(list())
        val top = bounds("Row 1").top
        compose.onRoot().performTouchInput { swipe(Offset(227f, 400f), Offset(227f, 200f), durationMillis = 500) }
        compose.waitForIdle()

        swipeDown(150f, from = 200f)
        assertSent()

        swipeDown(220f, from = 200f)
        swipeDown(220f, from = 200f)
        assertEquals(top, bounds("Row 1").top, 1f)
        assertSent("refreshing")
    }

    @OptIn(ExperimentalTestApi::class)
    @Test
    fun crown_doesNotPull() {
        show(list())

        compose.onRoot().performRotaryScrollInput { repeat(8) { rotateToScrollVertically(-64f) } }
        compose.waitForIdle()

        assertSent()
        assertEquals(0, spinners())
    }

    @Test
    fun pullWhileTheRowsLoad_doesNothing() {
        show(list())

        swipeDown(220f)
        swipeDown(220f)

        assertSent("refreshing")
    }

    @Test
    fun appThatLoadsByItself_showsTheSpinnerToo() {
        val list = node("List", button("Row 1"))
        show(list)

        change(list, "IsRefreshing", "true")
        assertEquals(1, spinners())

        change(list, "IsRefreshing", null)
        assertEquals(0, spinners())
    }

    @Test
    fun disabledListAndPlaceholders_areNotPulled() {
        listOf("IsEnabled" to "false", "IsPlaceholder" to "true").forEach { (name, value) ->
            val list = list().also { it.attributes[name] = value }
            pages.value = page(list)
            showIfNeeded()

            swipeDown(220f, from = 230f)

            assertSent()
            assertEquals(name, 0, spinners())
        }
    }

    @Test
    fun listWithoutARefreshing_isNotPulled() {
        show(node("List", *rows()))

        swipeDown(220f)

        assertSent()
        assertEquals(0, spinners())
    }

    @Test
    fun inAVerticalTabView_itRefreshesInsteadOfTurningBack() {
        val tabs = node("TabView", node("Tab", node("Label", node("#text").also { it.text = "First" })), node("Tab", list()))
        tabs.attributes["Style"] = "VerticalPage"
        tabs.attributes["SelectedIndex"] = "1"
        show(tabs)

        swipeDown(220f)

        assertSent("refreshing")
        compose.onNodeWithText("Row 1").assertIsDisplayed()
    }

    private fun spinners() = compose.onAllNodes(hasProgressBarRangeInfo(ProgressBarRangeInfo.Indeterminate)).fetchSemanticsNodes().size

    private fun spinnerBounds() = compose.onNode(hasProgressBarRangeInfo(ProgressBarRangeInfo.Indeterminate)).fetchSemanticsNode().boundsInRoot

    // With the way that a finger goes before it scrolls.
    private fun swipeDown(distance: Float, from: Float = bounds("Row 1").center.y) {
        compose.onRoot().performTouchInput { swipe(Offset(227f, from), Offset(227f, from + distance), durationMillis = 700) }
        compose.waitForIdle()
    }

    private fun change(node: UiNode, attribute: String, value: String?) {
        compose.runOnUiThread { if (value == null) node.attributes.remove(attribute) else node.attributes[attribute] = value }
        compose.waitForIdle()
    }

    private fun bounds(text: String): Rect = compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds

    private fun assertSent(vararg names: String) = compose.runOnIdle { assertEquals(names.toList(), sent) }

    private val pages = mutableStateOf<UiNode?>(null)
    private var isShown = false

    private fun page(content: UiNode) = node("#root", node("NavigationStack", node("Page", content).also { it.attributes["Route"] = "/${content.id}" }))

    private fun show(content: UiNode) {
        pages.value = page(content)
        showIfNeeded()
    }

    private fun showIfNeeded() {
        if (!isShown) {
            isShown = true
            compose.setContent {
                pages.value?.let { root ->
                    WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> sent += events[handler.toInt()] })
                }
            }
        }
        compose.waitForIdle()
    }

    private val events = mutableListOf<String>()

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { node ->
        children.forEach { it.parent = node }
        node.children += children
    }

    private fun list() = node("List", *rows()).also { it.listen("refreshing") }

    private fun rows() = (1..8).map { button("Row $it") }.toTypedArray()

    private fun button(text: String) = node("Button").also {
        it.attributes["Text"] = text
        it.listen("click", "click $text")
    }

    private fun UiNode.listen(event: String, name: String = event) {
        this.events[event] = this@PullToRefreshTest.events.size.toLong()
        this@PullToRefreshTest.events += name
    }
}
