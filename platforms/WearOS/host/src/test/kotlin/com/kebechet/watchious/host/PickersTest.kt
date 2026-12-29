package com.kebechet.watchious.host

import android.view.KeyEvent
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performScrollToIndex
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.width
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.shadows.ShadowDialog

// Picker and PickerGroup (https://github.com/Kebechet/Watchious/issues/130).
@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class PickersTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun pickerInAList_isARowThatOpensItsOptions() {
        show(node("List", picker("Reps", 3, selected = 1)))

        compose.onNodeWithText("Reps 2").assertIsDisplayed()
        compose.onNode(isRow).performClick()

        compose.onNode(hasText("Reps 1") and isSelectable()).assertIsNotSelected()
        compose.onNode(hasText("Reps 2") and isSelectable()).assertIsSelected()
        compose.onNode(hasText("Reps 3") and isSelectable()).performClick()

        compose.onNode(isSelectable()).assertDoesNotExist()
        compose.runOnIdle { assertEquals(listOf("selected=2"), sent) }
    }

    @Test
    fun chosenOption_onlyClosesTheOptions() {
        show(node("List", picker("Reps", 3, selected = 1)))

        compose.onNode(isRow).performClick()
        compose.onNode(hasText("Reps 2") and isSelectable()).performClick()

        compose.onNode(isSelectable()).assertDoesNotExist()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    @Test
    fun back_closesTheOptionsWithoutAChoice() {
        show(node("List", picker("Reps", 3, selected = 1)))
        compose.onNode(isRow).performClick()

        compose.runOnIdle {
            val dialog = ShadowDialog.getLatestDialog()
            dialog.dispatchKeyEvent(KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_BACK))
            dialog.dispatchKeyEvent(KeyEvent(KeyEvent.ACTION_UP, KeyEvent.KEYCODE_BACK))
        }

        compose.onNode(isSelectable()).assertDoesNotExist()
        compose.onNode(isRow).assertIsDisplayed()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    @Test
    fun options_openAtTheChosenOne() {
        show(node("List", picker("Reps", 40, selected = 24)))

        compose.onNode(isRow).performClick()

        compose.onNode(hasText("Reps 25") and isSelectable()).assertIsDisplayed()
        compose.onNodeWithText("Reps 1").assertDoesNotExist()
    }

    @Test
    fun style_winsOverThePlace() {
        show(
            node("List", picker("Reps", 3, selected = 0).also { it.attributes["Style"] = "Wheel" }),
        )
        compose.onNode(isRow).assertDoesNotExist()

        compose.runOnIdle {
            content.children.clear()
            content.children += picker("Sets", 3, selected = 0).also {
                it.parent = content
                it.attributes["Style"] = "NavigationLink"
            }
        }

        compose.onNode(isRow).assertIsDisplayed()
    }

    @Test
    fun disabledRow_doesNotOpen() {
        show(node("List", picker("Reps", 3, selected = 0).also { it.attributes["IsEnabled"] = "false" }))

        compose.onNode(isRow).assertIsNotEnabled().performClick()

        compose.onNode(isSelectable()).assertDoesNotExist()
    }

    @Test
    fun descriptionOfARow_keepsTheChosenOption() {
        show(node("List", picker("Reps", 3, selected = 1).also { it.attributes["Description"] = "Repetitions" }))

        compose.onNodeWithContentDescription("Repetitions, Reps 2").assertIsDisplayed()
    }

    @Test
    fun wheelsOfAGroup_shareTheWidth() {
        show(node("PickerGroup", picker("Reps", 3, selected = 0), label("×"), picker("Weight", 3, selected = 0)))

        val reps = compose.onNode(hasContentDescription("Reps, Reps 1")).getUnclippedBoundsInRoot()
        val weight = compose.onNode(hasContentDescription("Weight, Weight 1")).getUnclippedBoundsInRoot()
        val text = compose.onNodeWithText("×").getUnclippedBoundsInRoot()

        assertEquals(reps.width.value, weight.width.value, 1f)
        assertTrue("$reps", reps.width > 60.dp)
        assertTrue("$reps, $text, $weight", reps.right <= text.left && text.right <= weight.left)
    }

    @Test
    fun crown_turnsTheWheelOfAGroupThatWasTouched() {
        show(node("PickerGroup", picker("Reps", 9, selected = 0), picker("Weight", 9, selected = 0)))
        touch("Weight, Weight 1")

        turnCrown()

        compose.runOnIdle { assertEquals(listOf("Weight"), sentBy.distinct()) }
        sentBy.clear()
        touch("Reps, Reps 1")
        turnCrown()
        compose.runOnIdle { assertEquals(listOf("Reps"), sentBy.distinct()) }
    }

    @Test
    fun pickerInAGroupInAList_staysAWheel() {
        show(node("List", node("PickerGroup", picker("Reps", 3, selected = 0), picker("Weight", 3, selected = 0))))

        compose.onNode(isRow).assertDoesNotExist()
        compose.onNodeWithContentDescription("Reps, Reps 1").assertIsDisplayed()
    }

    @Test
    fun refusedOption_isLeftAgainAfterARest() {
        show(picker("Reps", 5, selected = 1))

        turnTo("Reps 4")
        compose.runOnIdle { assertEquals(listOf("selected=3"), sent) }
        compose.mainClock.advanceTimeBy(300)
        compose.onNodeWithContentDescription("Reps, Reps 4").assertIsDisplayed()

        compose.mainClock.advanceTimeBy(300)
        compose.onNodeWithContentDescription("Reps, Reps 2").assertIsDisplayed()
        compose.runOnIdle { assertEquals(listOf("selected=3"), sent) }
    }

    @Test
    fun acceptedOption_stays() {
        val picker = picker("Reps", 5, selected = 1)
        show(picker)

        turnTo("Reps 4")
        compose.runOnIdle { picker.attributes["SelectedIndex"] = "3" }
        compose.mainClock.advanceTimeBy(600)

        compose.onNodeWithContentDescription("Reps, Reps 4").assertIsDisplayed()
    }

    @Test
    fun answerToAnEarlierTurn_doesNotMoveTheWheel() {
        val picker = picker("Reps", 5, selected = 0)
        show(picker)

        turnTo("Reps 3")
        turnTo("Reps 5")
        compose.runOnIdle { picker.attributes["SelectedIndex"] = "2" }
        compose.mainClock.advanceTimeBy(100)
        compose.onNodeWithContentDescription("Reps, Reps 5").assertIsDisplayed()

        compose.runOnIdle { picker.attributes["SelectedIndex"] = "4" }
        compose.mainClock.advanceTimeBy(600)
        compose.onNodeWithContentDescription("Reps, Reps 5").assertIsDisplayed()
        compose.runOnIdle { assertEquals(listOf("selected=2", "selected=4"), sent) }
    }

    @Test
    fun turnBackBeforeTheAnswer_isReportedToo() {
        val picker = picker("Reps", 5, selected = 0)
        show(picker)

        turnTo("Reps 3")
        turnTo("Reps 1")

        compose.runOnIdle { assertEquals(listOf("selected=2", "selected=0"), sent) }
    }

    @Test
    fun optionOfThePage_isShownAtOnce() {
        val picker = picker("Reps", 5, selected = 0)
        show(picker)

        compose.runOnIdle { picker.attributes["SelectedIndex"] = "2" }

        compose.onNodeWithContentDescription("Reps, Reps 3").assertIsDisplayed()
        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    @Test
    fun otherOptions_showThePagesOne() {
        val picker = picker("Reps", 5, selected = 0)
        show(picker)
        turnTo("Reps 5")

        val wrong = mutableListOf<String>()

        for (count in listOf(5, 1, 9, 3, 7, 2, 8, 4, 6)) {
            for (selected in 0 until count) {
                compose.runOnIdle {
                    picker.attributes["Items"] = (1..count).joinToString("\n") { "Reps $it" }
                    picker.attributes["SelectedIndex"] = selected.toString()
                }
                compose.mainClock.advanceTimeBy(600)
                if (shownOption() != "Reps, Reps ${selected + 1}") {
                    wrong += "$selected of $count: ${shownOption()}"
                }
            }
        }

        assertEquals(emptyList<String>(), wrong)
        assertEquals(listOf("selected=4"), sent)
    }

    @Test
    fun optionsOfThePage_areShownFromWhereverTheWheelIs() {
        val picker = picker("Reps", 9, selected = 0)
        show(picker)
        val wrong = mutableListOf<String>()

        for (from in 0..8) {
            for (to in 0..8) {
                for (index in listOf(from, to)) {
                    compose.runOnIdle { picker.attributes["SelectedIndex"] = index.toString() }
                    compose.mainClock.advanceTimeBy(600)
                }
                if (shownOption() != "Reps, Reps ${to + 1}") {
                    wrong += "$from to $to: ${shownOption()}"
                }
            }
        }

        assertEquals(emptyList<String>(), wrong)
        assertEquals(emptyList<String>(), sent)
    }

    private fun shownOption(): String =
        compose.onNodeWithContentDescription("Reps, ", substring = true).fetchSemanticsNode().config[SemanticsProperties.ContentDescription].single()

    // TalkBack turns a wheel so.
    private fun turnTo(option: String) {
        compose.onNodeWithContentDescription("Reps, ", substring = true).performScrollToIndex(option.last().digitToInt() - 1)
        compose.onNodeWithContentDescription("Reps, $option").assertIsDisplayed()
    }

    private val isRow = SemanticsMatcher.expectValue(SemanticsProperties.Role, Role.DropdownList)

    private val sentBy = mutableListOf<String>()

    private fun touch(name: String) {
        compose.onNodeWithContentDescription(name).performTouchInput {
            down(center)
            up()
        }
    }

    private fun turnCrown() {
        compose.onRoot().performRotaryScrollInput { repeat(4) { rotateToScrollVertically(64f) } }
        compose.waitForIdle()
    }

    private val content = UiNode(1, "VStack")

    private fun show(node: UiNode) {
        node.parent = content
        content.children += node
        val page = UiNode(2, "Page").also {
            it.attributes["Route"] = "/"
            it.children += content
        }
        content.parent = page
        val navigation = UiNode(3, "NavigationStack").also { it.children += page }
        val root = UiNode(0, "#root").also { it.children += navigation }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { id, name, value ->
                sent += "$name=$value"
                names[id]?.let { sentBy += it }
            })
        }
    }

    private var lastId = 3
    private val names = mutableMapOf<Long, String>()

    private fun node(type: String, vararg children: UiNode): UiNode = UiNode(++lastId, type).also { node ->
        children.forEach { it.parent = node }
        node.children += children
    }

    private fun label(text: String): UiNode = node("Label").also { label ->
        label.children += UiNode(++lastId, UiNode.TEXT_TYPE).also { it.text = text }
    }

    private fun picker(name: String, count: Int, selected: Int): UiNode = node("Picker").also {
        it.attributes["Text"] = name
        it.attributes["Items"] = (1..count).joinToString("\n") { number -> "$name $number" }
        it.attributes["SelectedIndex"] = selected.toString()
        it.events["selected"] = it.id.toLong()
        names[it.id.toLong()] = name
    }
}
