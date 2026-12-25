package com.kebechet.watchious.host

import android.app.Activity
import android.app.Application
import android.app.RemoteInput
import android.content.Intent
import android.os.Bundle
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextInputSelection
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.height
import androidx.test.core.app.ApplicationProvider
import androidx.wear.input.RemoteInputIntentHelper
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

// C# answers an edit a moment later. https://github.com/Kebechet/Watchious/issues/233
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class TextFieldTest {
    @get:Rule
    val compose = createComposeRule()

    private val activity = Robolectric.buildActivity(Activity::class.java).get()
    private val systemInput = SystemInput(activity)
    private val sent = mutableListOf<String?>()
    private val node = UiNode(3, "TextField").also {
        it.attributes["Text"] = "Hi"
        it.events["changed"] = 7L
        it.events["completed"] = 8L
    }
    private val editor = UiNode(4, "Editor").also {
        it.attributes["Text"] = "One\nTwo"
        it.events["changed"] = 9L
    }

    @Before
    fun show() {
        val page = UiNode(2, "Page").also {
            it.attributes["Route"] = "/"
            it.children.add(node)
            it.children.add(editor)
        }
        val root = UiNode(0, "#root").also { it.children.add(UiNode(1, "NavigationStack").also { stack -> stack.children.add(page) }) }
        compose.setContent {
            CompositionLocalProvider(LocalSystemInput provides systemInput) {
                WatchiousScreen(
                    root,
                    error = null,
                    onDismissError = {},
                    dispatch = { _, eventName, value -> sent += if (eventName == "completed") "done" else value },
                )
            }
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

    @Test
    fun doneOnTheKeyboard_followsTheText() {
        type("!")
        field().performImeAction()

        assertEquals(listOf("Hi!", "done"), sent)
    }

    @Test
    fun fullField_takesNoMoreLetters() {
        set("MaxLength", "4")

        type(" you")
        field().performTextInputSelection(TextRange(0))
        draw()
        type("X")

        field().assertTextEquals("Hi y")
        assertEquals(listOf("Hi y"), sent)
    }

    // An emoji is two of C#'s characters.
    @Test
    fun tooLongText_isCutBetweenLetters() {
        set("MaxLength", "4")

        type("!🏃🏃")

        field().assertTextEquals("Hi!")
    }

    @Test
    fun readOnlyField_takesNoText() {
        set("IsReadOnly", "true")

        compose.onAllNodes(hasSetTextAction() and hasText("Hi")).fetchSemanticsNodes().let { assertTrue(it.isEmpty()) }
        compose.onNode(hasText("Hi")).assertExists()
    }

    @Test
    fun editor_keepsTheLinesAndIsThreeHigh() {
        val isEditor = hasText("One\nTwo")
        val lines = compose.onNode(isEditor).getUnclippedBoundsInRoot().height

        compose.onNode(isEditor and hasSetTextAction()).performTextInputSelection(TextRange(7))
        draw()
        compose.onNode(isEditor and hasSetTextAction()).performTextInput("\nThree")
        draw()

        assertEquals(listOf("One\nTwo\nThree"), sent)
        assertEquals(lines, compose.onNode(hasText("One\nTwo\nThree")).getUnclippedBoundsInRoot().height)
    }

    @Test
    fun systemInput_givesItsTextAndIsDone() {
        set("UseSystemInput", "true")
        set("Placeholder", "Reply")

        compose.onNode(hasClickAction() and hasText("Hi")).performClick()
        val request = shadowOf(activity).nextStartedActivityForResult
        val inputs = RemoteInputIntentHelper.getRemoteInputsExtra(request.intent)!!
        compose.runOnIdle { assertTrue(systemInput.onActivityResult(request.requestCode, resultOf(inputs.single(), "On my way"))) }
        draw()

        assertTrue(RemoteInputIntentHelper.isActionRemoteInput(request.intent))
        assertEquals("Reply", inputs.single().label)
        assertEquals(listOf("On my way", "done"), sent)
        compose.onNode(hasText("On my way")).assertExists()
    }

    @Test
    fun systemInputTheUserLeft_changesNothing() {
        set("UseSystemInput", "true")

        compose.onNode(hasClickAction() and hasText("Hi")).performClick()
        val request = shadowOf(activity).nextStartedActivityForResult

        compose.runOnIdle { assertTrue(systemInput.onActivityResult(request.requestCode, null)) }
        assertFalse(systemInput.onActivityResult(request.requestCode + 1, null))
        assertEquals(emptyList<String?>(), sent)
    }

    @Test
    fun watchWithoutASystemInput_opensTheKeyboard() {
        shadowOf(ApplicationProvider.getApplicationContext<Application>()).checkActivities(true)
        set("UseSystemInput", "true")

        compose.onNode(hasClickAction() and hasText("Hi")).performClick()
        draw()

        assertNull(shadowOf(activity).nextStartedActivityForResult)
        type("!")
        assertEquals(listOf("Hi!"), sent)
    }

    @Test
    fun readOnlyOrDisabledField_opensNoSystemInput() {
        set("UseSystemInput", "true")
        set("IsReadOnly", "true")
        compose.onNode(hasClickAction() and hasText("Hi")).assertIsNotEnabled()
    }

    private fun field() = compose.onNode(hasSetTextAction() and SemanticsMatcher("isn't the editor") { "One" !in it.config.toString() })

    private fun type(text: String) {
        field().performTextInput(text)
        draw()
    }

    private fun draw() {
        compose.waitForIdle()
        compose.mainClock.advanceTimeBy(50)
    }

    private fun set(name: String, value: String) {
        compose.runOnIdle { node.attributes[name] = value }
        compose.waitForIdle()
        draw()
    }

    private fun resultOf(input: RemoteInput, text: String) = Intent().also {
        RemoteInput.addResultsToIntent(arrayOf(input), it, Bundle().apply { putCharSequence(input.resultKey, text) })
    }

    private fun answer(text: String) {
        compose.runOnIdle { node.attributes["Text"] = text }
        compose.waitForIdle()
        compose.mainClock.advanceTimeBy(50)
    }

    private fun rest() = compose.mainClock.advanceTimeBy(600)
}
