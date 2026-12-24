package com.kebechet.watchious.host

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// https://github.com/Kebechet/Watchious/issues/227
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class EdgeButtonTest {
    @get:Rule
    val compose = createComposeRule()

    private val clicked = mutableListOf<Long>()

    @Test
    fun pageThatDoesNotScroll_showsIt() {
        show(node("VStack", label("Row")))

        compose.onNodeWithText("Add").assertIsDisplayed().performClick()

        compose.runOnIdle { assertEquals(listOf(CLICK), clicked) }
    }

    @Test
    fun list_showsIt() {
        show(node("List", label("Row")))

        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    @Test
    fun shortScrollView_showsIt() {
        show(node("ScrollView", label("Row")))

        compose.onNodeWithText("Add").assertIsDisplayed().performClick()

        compose.runOnIdle { assertEquals(listOf(CLICK), clicked) }
    }

    @Test
    fun longScrollView_showsItAtItsEnd() {
        val rows = Array(20) { label("Row $it") }
        show(node("ScrollView", *rows))

        compose.onNodeWithText("Add").assertIsNotDisplayed()
        repeat(5) { compose.onRoot().performTouchInput { swipeUp() } }

        compose.onNodeWithText("Row 19").assertIsDisplayed()
        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    @Test
    fun scrollViewThatGrows_hidesIt() {
        val rows = node("VStack", label("Row"))
        show(node("ScrollView", rows))

        compose.onNodeWithText("Add").assertIsDisplayed()
        compose.runOnIdle { rows.children.addAll(List(20) { label("Row $it") }) }

        compose.onNodeWithText("Add").assertIsNotDisplayed()
    }

    private fun show(content: UiNode) {
        val button = node("Wear.EdgeButton")
        button.attributes["Text"] = "Add"
        button.events["click"] = CLICK
        val page = node("Page", content, button)
        page.attributes["Route"] = "/"
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> clicked += handler })
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private companion object {
        const val CLICK = 7L
    }
}
