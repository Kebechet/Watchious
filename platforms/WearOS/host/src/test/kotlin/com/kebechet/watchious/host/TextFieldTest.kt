package com.kebechet.watchious.host

import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.performTextInput
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// C# answers an edit a moment later. https://github.com/Kebechet/Watchious/issues/233
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class TextFieldTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String?>()
    private val node = UiNode(3, "TextField").also {
        it.attributes["Text"] = "Hi"
        it.events["changed"] = 7L
    }

    @Before
    fun show() {
        val page = UiNode(2, "Page").also {
            it.attributes["Route"] = "/"
            it.children.add(node)
        }
        val root = UiNode(0, "#root").also { it.children.add(UiNode(1, "NavigationStack").also { stack -> stack.children.add(page) }) }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, value -> sent += value })
        }
        compose.mainClock.autoAdvance = false
    }

    @Test
    fun answerToAnEarlierEdit_keepsTheNewerText() {
        field().performTextInput(" a")
        field().performTextInput("b")
        answer("Hi a")

        field().assertTextEquals("Hi ab")
        answer("Hi ab")
        rest()

        field().assertTextEquals("Hi ab")
        assertEquals(listOf("Hi a", "Hi ab"), sent)
    }

    @Test
    fun textThePageChanged_showsAfterARest() {
        field().performTextInput(" a")
        answer("HI A")

        field().assertTextEquals("Hi a")
        rest()

        field().assertTextEquals("HI A")
    }

    @Test
    fun textThePageRefused_isTakenBackAfterARest() {
        field().performTextInput(" a")
        rest()

        field().assertTextEquals("Hi")
    }

    @Test
    fun textThePageSetsByItself_showsAtOnce() {
        answer("")

        field().assertTextEquals("")
    }

    private fun field() = compose.onNode(hasSetTextAction())

    private fun answer(text: String) {
        compose.runOnIdle { node.attributes["Text"] = text }
        compose.waitForIdle()
        compose.mainClock.advanceTimeBy(50)
    }

    private fun rest() = compose.mainClock.advanceTimeBy(600)
}
