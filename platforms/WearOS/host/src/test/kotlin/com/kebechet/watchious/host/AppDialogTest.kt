package com.kebechet.watchious.host

import android.app.Activity
import android.view.KeyEvent
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextReplacement
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import org.robolectric.shadows.ShadowDialog
import org.robolectric.util.ReflectionHelpers
import org.robolectric.util.ReflectionHelpers.ClassParameter

// https://github.com/Kebechet/Watchious/issues/55
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class AppDialogTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun alert_sendsTheButtonTheUserTapped() {
        show(alert())

        compose.onNodeWithText("Delete this workout?").assertIsDisplayed()
        compose.onNodeWithText("It can't be undone.").assertIsDisplayed()
        compose.onNodeWithContentDescription("Delete").performClick()
        compose.onNodeWithContentDescription("Cancel").performClick()

        compose.runOnIdle { assertEquals(listOf("click Delete", "click Cancel"), sent) }
    }

    @Test
    fun alertWithOneButton_showsItsText() {
        show(node("Dialog", button("OK", "Cancel")).with("Title" to "Phone not reachable"))

        compose.onNodeWithText("OK").performClick()

        compose.runOnIdle { assertEquals(listOf("click OK"), sent) }
    }

    @Test
    fun actionSheet_showsAllItsButtons() {
        val buttons = List(6) { button("Choice $it") } + button("Delete", "Destructive") + button("Cancel", "Cancel")
        show(node("Dialog", *buttons.toTypedArray()).with("Title" to "Workout", "Style" to "ActionSheet"))

        compose.onNodeWithText("Choice 0").performClick()
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText("Cancel"))
        compose.onNodeWithText("Cancel").performClick()

        compose.runOnIdle { assertEquals(listOf("click Choice 0", "click Cancel"), sent) }
    }

    @Test
    fun prompt_sendsTheText() {
        val field = node("TextField").with("Text" to "", "Placeholder" to "Run")
        field.events["changed"] = handler("changed")
        show(node("Dialog", field, button("Save"), button("Cancel", "Cancel")).with("Title" to "Name"))

        compose.onNode(hasSetTextAction()).assertIsDisplayed().assertContentDescriptionEquals("Run")
        compose.onNode(hasSetTextAction()).performTextReplacement("Evening run")

        compose.runOnIdle { assertEquals(listOf("changed=Evening run"), sent) }
    }

    @Test
    fun backButton_dismissesIt() {
        show(alert())

        @Suppress("DEPRECATION")
        compose.runOnIdle { ShadowDialog.getLatestDialog().onBackPressed() }

        compose.runOnIdle { assertEquals(listOf("dismissed"), sent) }
    }

    @Test
    fun nextDialog_showsInPlaceOfTheOneThatCloses() {
        val stack = show(alert())
        compose.runOnIdle {
            stack.children.removeAt(1)
            stack.children += node("Dialog", button("Yes"), button("No", "Cancel")).with("Title" to "Another one?")
        }

        compose.onNodeWithText("Another one?").assertIsDisplayed()
        compose.onNodeWithText("Delete this workout?").assertDoesNotExist()
        compose.onNodeWithContentDescription("Yes").performClick()

        compose.runOnIdle { assertEquals(listOf("click Yes"), sent) }
    }

    @Test
    fun closedDialog_isGoneAndSendsNothing() {
        val stack = show(alert())
        val delete: SemanticsNodeInteraction = compose.onNodeWithContentDescription("Delete")
        compose.mainClock.autoAdvance = false
        compose.runOnIdle { stack.children.removeAt(1) }
        compose.mainClock.advanceTimeByFrame()
        delete.performClick()
        compose.mainClock.autoAdvance = true

        compose.onNodeWithText("Delete this workout?").assertDoesNotExist()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    // https://github.com/Kebechet/Watchious/issues/112
    @Test
    fun confirmation_closesByItself() {
        compose.mainClock.autoAdvance = false
        show(confirmation("Success", "Saved").with("Duration" to "1500"))

        compose.mainClock.advanceTimeBy(1400)
        compose.onNodeWithContentDescription("Saved").assertIsDisplayed()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
        compose.mainClock.advanceTimeBy(200)

        compose.runOnIdle { assertEquals(listOf("dismissed"), sent) }
    }

    @Test
    fun confirmationWithoutADuration_showsForMaterialsFourSeconds() {
        compose.mainClock.autoAdvance = false
        show(confirmation("OpenOnPhone", "Go on there"))

        compose.mainClock.advanceTimeBy(3900)
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
        compose.mainClock.advanceTimeBy(200)

        compose.runOnIdle { assertEquals(listOf("dismissed"), sent) }
    }

    // Without native graphics every character is a pixel wide, so that each text fits along the edge.
    @Test
    @GraphicsMode(GraphicsMode.Mode.NATIVE)
    fun confirmationWithALongText_showsItInLines() {
        show(confirmation("Failure", "Your workout couldn't be sent to the phone"))
        compose.waitForIdle()
        compose.mainClock.advanceTimeBy(1000)

        compose.onNodeWithText("Your workout couldn't be sent to the phone").assertIsDisplayed()
    }

    // https://github.com/Kebechet/Watchious/issues/146
    @Test
    fun openDialog_leavesTheWatchsExtraButtonsToTheActivity() {
        val activity = Robolectric.buildActivity(KeyActivity::class.java).get()
        show(alert(), activity)

        compose.runOnIdle {
            press(KeyEvent.KEYCODE_STEM_1)
            press(KeyEvent.KEYCODE_ENTER)
        }

        assertEquals(listOf(KeyEvent.KEYCODE_STEM_1), activity.keys)
    }

    @Test
    fun errorOverTheApp_hasTheAppsWordsForIt() {
        val stack = node("NavigationStack").with("ErrorText" to "Niečo sa pokazilo")
        compose.setContent { WatchiousScreen(node("Root", stack), HostError("Late click failed"), onDismissError = {}, dispatch = { _, _, _ -> }) }

        compose.onNodeWithText("Niečo sa pokazilo").assertIsDisplayed()
        compose.onNodeWithText("Late click failed").assertExists()
    }

    private fun confirmation(kind: String, text: String) =
        node("Dialog").with("Style" to "Confirmation", "Kind" to kind, "Title" to text)

    private val handlers = mutableListOf<String>()

    private fun handler(name: String): Long {
        handlers += name
        return handlers.size - 1L
    }

    // As ViewRootImpl does with a key that no view of the window takes.
    private fun press(key: Int) {
        ReflectionHelpers.callInstanceMethod<Any?>(
            ShadowDialog.getLatestDialog().window!!.decorView,
            "dispatchUnhandledKeyEvent",
            ClassParameter.from(KeyEvent::class.java, KeyEvent(KeyEvent.ACTION_DOWN, key)),
        )
    }

    class KeyActivity : Activity() {
        val keys = mutableListOf<Int>()

        override fun dispatchKeyEvent(event: KeyEvent): Boolean {
            keys += event.keyCode
            return true
        }
    }

    private fun show(dialog: UiNode, activity: Activity? = null): UiNode {
        dialog.events["dismissed"] = handler("dismissed")
        val page = node("Page", node("Label", node(UiNode.TEXT_TYPE).also { it.text = "Workout" })).with("Route" to "/")
        val stack = node("NavigationStack", page, dialog)
        val root = node("#root", stack)
        compose.setContent {
            CompositionLocalProvider(LocalContext provides (activity ?: LocalContext.current)) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, value ->
                    sent += handlers[handler.toInt()] + value?.let { "=$it" }.orEmpty()
                })
            }
        }
        return stack
    }

    private fun alert() = node("Dialog", button("Delete", "Destructive"), button("Cancel", "Cancel"))
        .with("Title" to "Delete this workout?", "Message" to "It can't be undone.", "Style" to "Alert")

    private fun button(text: String, role: String? = null): UiNode {
        val button = node("Button").with("Text" to text)
        role?.let { button.attributes["Role"] = it }
        button.events["click"] = handler("click $text")
        return button
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun UiNode.with(vararg values: Pair<String, String>) = also { it.attributes.putAll(values) }
}
