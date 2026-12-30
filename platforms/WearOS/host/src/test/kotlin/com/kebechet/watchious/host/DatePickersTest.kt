package com.kebechet.watchious.host

import android.provider.Settings
import android.view.KeyEvent
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performRotaryScrollInput
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.annotation.Config
import org.robolectric.shadows.ShadowDialog

// DatePicker, TimePicker and DurationPicker (https://github.com/Kebechet/Watchious/issues/130).
@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "en-rUS-w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class DatePickersTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun time_isChosenWithTheCrown() {
        show(picker("TimePicker", "Time" to "06:45:00"))

        compose.onNodeWithText("6:45 AM").assertIsDisplayed()
        compose.onNode(isRow).performClick()
        compose.onNodeWithContentDescription("AM").assertIsDisplayed()
        turnCrown()
        compose.onNodeWithContentDescription("Confirm").performClick()

        compose.onNodeWithContentDescription("Confirm").assertDoesNotExist()
        compose.runOnIdle { assertEquals(listOf("selected=08:45:00"), sent) }
    }

    @Test
    fun time_hasTheWatchsTwentyFourHours() {
        Settings.System.putString(RuntimeEnvironment.getApplication().contentResolver, Settings.System.TIME_12_24, "24")
        show(picker("TimePicker", "Time" to "18:05:00"))

        compose.onNodeWithText("18:05").assertIsDisplayed()
        compose.onNode(isRow).performClick()

        compose.onNodeWithContentDescription("18 Hours").assertIsDisplayed()
        compose.onNodeWithContentDescription("PM").assertDoesNotExist()
    }

    @Test
    fun time_withSeconds_showsThemInBothPlaces() {
        show(picker("TimePicker", "Time" to "09:05:30", "ShowsSeconds" to "true"))

        compose.onNodeWithText("9:05:30 AM").assertIsDisplayed()
        compose.onNode(isRow).performClick()

        compose.onNodeWithContentDescription("30 Seconds").assertIsDisplayed()
    }

    @Test
    fun chosenTime_onlyClosesTheScreen() {
        show(picker("TimePicker", "Time" to "06:45:00"))

        compose.onNode(isRow).performClick()
        compose.onNodeWithContentDescription("Confirm").performClick()

        compose.onNodeWithContentDescription("Confirm").assertDoesNotExist()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    @Test
    fun back_closesTheScreenWithoutAChoice() {
        show(picker("TimePicker", "Time" to "06:45:00"))
        compose.onNode(isRow).performClick()
        turnCrown()

        compose.runOnIdle {
            val dialog = ShadowDialog.getLatestDialog()
            dialog.dispatchKeyEvent(KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_BACK))
            dialog.dispatchKeyEvent(KeyEvent(KeyEvent.ACTION_UP, KeyEvent.KEYCODE_BACK))
        }

        compose.onNodeWithContentDescription("Confirm").assertDoesNotExist()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    @Test
    fun date_isChosenPartByPart() {
        show(date("2026-05-03"))

        compose.onNodeWithText("May 3, 2026").assertIsDisplayed()
        compose.onNode(isRow).performClick()
        turnCrown()
        compose.onNodeWithContentDescription("Next").performClick()
        turnCrown()
        compose.onNodeWithContentDescription("Next").performClick()
        compose.onNodeWithContentDescription("Confirm").performClick()

        compose.runOnIdle { assertEquals(listOf("selected=2026-07-05"), sent) }
    }

    // Material's screen would throw.
    @Test
    fun dateOutsideOfItsLimits_opensAtTheNearestOne() {
        show(date("2026-05-03", earliest = "2027-02-10", latest = "2020-01-01"))

        compose.onNode(isRow).performClick()

        compose.onNodeWithContentDescription("February").assertIsDisplayed()
    }

    @Test
    fun duration_leavesItsZerosOut() {
        show(picker("DurationPicker", "Duration" to "5400", "Units" to "HoursMinutesSeconds"))

        compose.onNodeWithText("1 hr, 30 min").assertIsDisplayed()
        compose.runOnIdle { picker.attributes["Duration"] = "0" }
        compose.onNodeWithText("0 sec").assertIsDisplayed()
        compose.runOnIdle { picker.attributes["Units"] = "HoursMinutes" }
        compose.onNodeWithText("0 min").assertIsDisplayed()
    }

    @Test
    fun duration_isChosenInItsUnits() {
        show(picker("DurationPicker", "Duration" to "90", "Units" to "MinutesSeconds"))

        compose.onNode(isRow).performClick()
        compose.onNodeWithContentDescription("30 Seconds").assertIsDisplayed()
        compose.onNode(hasContentDescription("Hours", substring = true)).assertDoesNotExist()
        turnCrown()
        compose.onNodeWithContentDescription("Confirm").performClick()

        compose.runOnIdle { assertEquals(listOf("selected=210"), sent) }
    }

    @Test
    fun duration_canBeLongerThanADay() {
        show(picker("DurationPicker", "Duration" to "129600", "Units" to "HoursMinutes"))

        compose.onNodeWithText("36 hr").assertIsDisplayed()
        compose.onNode(isRow).performClick()
        compose.onNodeWithContentDescription("36 Hours").assertIsDisplayed()
        turnCrown()
        compose.onNodeWithContentDescription("Confirm").performClick()

        compose.runOnIdle { assertEquals(listOf("selected=136800"), sent) }
    }

    // The page would lose the user's turns otherwise.
    @Test
    fun valueThatChangesMeanwhile_doesNotTurnTheOpenScreen() {
        show(picker("DurationPicker", "Duration" to "90", "Units" to "MinutesSeconds"))
        compose.onNode(isRow).performClick()

        compose.runOnIdle { picker.attributes["Duration"] = "600" }

        compose.onNodeWithContentDescription("1 Minute").assertIsDisplayed()
    }

    @Test
    fun disabledRow_doesNotOpen() {
        show(picker("TimePicker", "Time" to "06:45:00", "IsEnabled" to "false"))

        compose.onNode(isRow).assertIsNotEnabled().performClick()

        compose.onNodeWithContentDescription("Confirm").assertDoesNotExist()
    }

    private val isRow = SemanticsMatcher.expectValue(SemanticsProperties.Role, Role.DropdownList)

    // Two options further, on the wheel that has the focus.
    private fun turnCrown() {
        compose.onAllNodes(isRoot()).onLast().performRotaryScrollInput { repeat(4) { rotateToScrollVertically(64f) } }
        compose.waitForIdle()
    }

    private lateinit var picker: UiNode

    private fun date(date: String, earliest: String = "1900-01-01", latest: String = "2100-12-31"): UiNode =
        picker("DatePicker", "Date" to date, "MinimumDate" to earliest, "MaximumDate" to latest)

    private fun picker(type: String, vararg attributes: Pair<String, String>): UiNode = UiNode(4, type).also {
        it.attributes["Text"] = "Name"
        it.attributes += attributes
        it.events["selected"] = 1L
    }

    private fun show(node: UiNode) {
        picker = node
        val list = UiNode(1, "List").also { it.children += node }
        node.parent = list
        val page = UiNode(2, "Page").also {
            it.attributes["Route"] = "/"
            it.children += list
        }
        list.parent = page
        val navigation = UiNode(3, "NavigationStack").also { it.children += page }
        val root = UiNode(0, "#root").also { it.children += navigation }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, name, value -> sent += "$name=$value" })
        }
    }
}
