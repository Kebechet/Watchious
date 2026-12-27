package com.kebechet.watchious.host

import android.view.HapticFeedbackConstants
import android.view.View
import android.view.ViewConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.click
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

// IsFocused of the controls that the crown turns (FocusableView.cs), and what a DigitalCrownRotation says about the crown.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class CrownFocusTest {
    @get:Rule
    val compose = createComposeRule()

    // "minutes changed 6.0"
    private val sent = mutableListOf<String>()
    private lateinit var view: View

    @Test
    fun focusedControl_inAList_hasTheCrownAsThePageOpens() {
        show(node("List", label("title"), crown("hours"), crown("minutes").with("IsFocused", "true")))

        turn(1)

        assertSent("minutes changed 6.0")
    }

    @Test
    fun touch_onAnotherControl_takesTheCrown() {
        show(node("List", crown("hours"), crown("minutes").with("IsFocused", "true")))

        touch("hours")
        turn(1)

        assertSent("hours focuschanged true", "minutes focuschanged false", "hours changed 6.0")
    }

    @Test
    fun touch_besideTheControl_letsTheCrownScrollAgain() {
        show(node("List", crown("minutes").with("IsFocused", "true"), *(1..20).map { label("row$it") }.toTypedArray()))

        touch("row4")
        val before = topOf("row4")
        turn(1)

        assertSent("minutes focuschanged false")
        assertTrue(topOf("row4") < before)
    }

    @Test
    fun app_givesAndTakesTheCrown() {
        val minutes = crown("minutes")
        show(node("List", crown("hours"), minutes))

        turn(1)
        compose.runOnIdle { minutes.attributes["IsFocused"] = "true" }
        turn(1)
        compose.runOnIdle { minutes.attributes.remove("IsFocused") }
        turn(1)

        assertSent("minutes changed 6.0")
    }

    // C#'s answers to the events: the crown stays where the user's last touch gave it.
    @Test
    fun answers_ofTheApp_doNotMoveTheCrown() {
        val hours = crown("hours")
        val minutes = crown("minutes")
        show(node("List", hours, minutes))

        touch("hours")
        touch("minutes")
        compose.runOnIdle { hours.attributes["IsFocused"] = "true" }
        compose.runOnIdle {
            hours.attributes.remove("IsFocused")
            minutes.attributes["IsFocused"] = "true"
        }
        turn(1)

        assertEquals("minutes changed 6.0", sent.last())
    }

    @Test
    fun firstControl_whereNothingScrolls_hasTheCrownFromTheStart() {
        show(crown("hours"), crown("minutes"))

        turn(1)

        assertSent("hours focuschanged true", "hours changed 6.0")
    }

    @Test
    fun focusedControl_whereNothingScrolls_hasTheCrownInsteadOfTheFirst() {
        show(crown("hours"), crown("minutes").with("IsFocused", "true"))

        turn(1)

        assertEquals("minutes changed 6.0", sent.last())
    }

    @Test
    fun focusedPicker_inAList_turnsAsThePageOpens() {
        show(node("List", label("title"), picker("reps").with("IsFocused", "true")))

        turn(1)
        compose.mainClock.advanceTimeBy(1000)

        assertTrue("$sent", sent.single().startsWith("reps selected"))
    }

    @Test
    fun continuousCrown_goesOnAtTheOtherEnd() {
        show(crown("minutes", value = "59").with("IsContinuous", "true"))

        turn(1)
        turn(1)
        turn(-2)

        assertSent("minutes focuschanged true", "minutes changed 0.0", "minutes changed 1.0", "minutes changed 59.0")
    }

    @Test
    fun crown_stopsAtTheEnd() {
        show(crown("minutes", value = "58"))

        turn(4)

        assertSent("minutes focuschanged true", "minutes changed 59.0")
    }

    @Test
    fun lowerSensitivity_needsMoreOfTheCrown() {
        show(crown("minutes").with("Sensitivity", "Low"))

        turn(5)
        turn(1)
        turn(12)

        assertSent("minutes focuschanged true", "minutes changed 6.0", "minutes changed 8.0")
    }

    @Test
    fun restingCrown_isIdleOnce() {
        show(crown("minutes").on("idle"))
        compose.waitForIdle()
        compose.mainClock.autoAdvance = false

        turn(1)
        compose.mainClock.advanceTimeBy(300)
        turn(1)
        compose.mainClock.advanceTimeBy(300)
        val whileTurning = sent.toList()
        compose.mainClock.advanceTimeBy(3000)

        assertEquals(listOf("minutes focuschanged true", "minutes changed 6.0", "minutes changed 7.0"), whileTurning)
        assertEquals(whileTurning + "minutes idle null", sent)
    }

    @Test
    fun hapticFeedback_canBeLeftOut() {
        val minutes = crown("minutes").with("IsHapticFeedbackEnabled", "false")
        show(minutes)

        turn(1)
        val without = shadowOf(view).lastHapticFeedbackPerformed()
        compose.runOnIdle { minutes.attributes.remove("IsHapticFeedbackEnabled") }
        turn(1)

        assertEquals(-1, without)
        assertEquals(HapticFeedbackConstants.CLOCK_TICK, shadowOf(view).lastHapticFeedbackPerformed())
    }

    private fun touch(tag: String) {
        compose.onNodeWithTag(tag).performTouchInput { click() }
        compose.waitForIdle()
    }

    @OptIn(ExperimentalTestApi::class)
    private fun turn(steps: Int) {
        val factor = ViewConfiguration.get(view.context).scaledVerticalScrollFactor
        compose.onRoot().performRotaryScrollInput {
            rotateToScrollVertically(steps * factor)
            advanceEventTime(16)
        }
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
    }

    private fun topOf(tag: String) = compose.onNodeWithTag(tag).getUnclippedBoundsInRoot().top

    private fun assertSent(vararg expected: String) {
        compose.waitForIdle()
        assertEquals(expected.toList(), sent)
    }

    private fun show(vararg content: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", *content).with("Route", "/")))
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}) { id, name, value ->
                val control = controls.getValue(id)
                sent += "${control.attributes["AutomationId"]} $name $value"
                if (name == "changed" && value != null) {
                    control.attributes["Value"] = value
                }
            }
        }
        compose.waitForIdle()
    }

    private var nextId = 0

    private val controls = mutableMapOf<Long, UiNode>()

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun crown(tag: String, value: String = "5") =
        node("DigitalCrownRotation", label("$tag-label")).with("AutomationId", tag).with("Value", value).with("From", "0").with("Through", "59").with("By", "1")
            .on("changed").on("focuschanged")

    private fun picker(tag: String) =
        node("Picker").with("AutomationId", tag).with("Items", "6\n8\n10").with("SelectedIndex", "0").with("Style", "Wheel").on("selected").on("focuschanged")

    private fun label(tag: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = tag }).with("AutomationId", tag)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }

    private fun UiNode.on(name: String) = also {
        val eventId = id * 100L + events.size
        events[name] = eventId
        controls[eventId] = this
    }
}
