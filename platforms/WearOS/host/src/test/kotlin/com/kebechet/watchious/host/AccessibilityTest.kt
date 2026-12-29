package com.kebechet.watchious.host

import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasProgressBarRangeInfo
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.isHeading
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.performTouchInput
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// What TalkBack gets of the controls, and what UI tests find them by.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class AccessibilityTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun description_isSaidInsteadOfTheText() {
        show(control("Button", "click", "Text" to "+", "Description" to "Add a set"))

        compose.onNodeWithText("+").assertDoesNotExist()
        compose.onNodeWithContentDescription("Add a set").performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf("click=null"), sent) }
    }

    @Test
    fun hint_followsTheName() {
        show(
            node(
                "VStack",
                control("Button", "click", "Text" to "Add", "Hint" to "Opens the list", "AutomationId" to "add"),
                node("Label", text("Steps"), "Hint" to "Of today", "AutomationId" to "steps"),
                node("LabeledContent", "Text" to "Distance", "Value" to "3 km", "Hint" to "Of today", "AutomationId" to "distance"),
            ),
        )

        compose.onNodeWithTag("add").assertContentDescriptionEquals("Add, Opens the list")
        compose.onNodeWithTag("steps").assertContentDescriptionEquals("Steps, Of today")
        compose.onNodeWithTag("distance").assertContentDescriptionEquals("Distance, 3 km, Of today")
    }

    @Test
    fun headings_areMarked() {
        show(node("VStack", node("Label", text("Today"), "IsHeading" to "true"), node("Label", text("Steps"))))

        compose.onNode(isHeading()).assertTextIs("Today")
    }

    @Test
    fun hiddenControl_isFoundOnlyByItsId() {
        show(node("VStack", node("Label", text("Decoration"), "IsAccessibilityHidden" to "true", "AutomationId" to "decoration"), node("Label", text("Steps"))))

        compose.onNodeWithText("Decoration").assertDoesNotExist()
        compose.onNodeWithTag("decoration").assertExists()
        compose.onNodeWithText("Steps").assertExists()
    }

    @Test
    fun describedStack_isOneElement() {
        show(node("HStack", node("Label", text("72")), node("Label", text("bpm")), "Description" to "72 beats per minute"))

        compose.onNodeWithContentDescription("72 beats per minute").assertExists()
        compose.onNodeWithText("72").assertDoesNotExist()
        compose.onNodeWithText("bpm").assertDoesNotExist()
    }

    @Test
    fun hintOfAStack_followsWhatIsInIt() {
        show(
            node(
                "VStack",
                control("HStack", "tapped", "Hint" to "Starts it again", "AutomationId" to "tapped").having(
                    node("Label", text("Squats")),
                    node("VStack", node("Label", text("3 sets")), node("Label", text("secret"), "IsAccessibilityHidden" to "true"), node("Label", text("gone"), "IsVisible" to "false")),
                    node("Label", text("loading"), "IsPlaceholder" to "true"),
                    node("Image", "Source" to "squat.png", "Description" to "A squat"),
                ),
                node("LabeledContent", node("Label", text("3 km")), "Text" to "Distance", "Hint" to "Of today", "AutomationId" to "distance"),
            ),
        )

        compose.onNodeWithTag("tapped").assertContentDescriptionEquals("Squats, 3 sets, A squat, Starts it again")
        compose.onNodeWithTag("distance").assertContentDescriptionEquals("Distance, 3 km, Of today")
        compose.onNodeWithText("Squats").assertDoesNotExist()
        compose.onNodeWithTag("tapped").performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf("tapped=null"), sent) }
    }

    @Test
    fun hintOfAStackWithMoreThanTexts_leavesThemTheirOwnWords() {
        show(
            node(
                "VStack",
                node("HStack", node("Label", text("Goal")), node("ProgressView", "Value" to "0.5"), "Hint" to "Of today", "AutomationId" to "progress"),
                control("HStack", "tapped", "Hint" to "Opens it", "AutomationId" to "tapped").having(node("Label", text("Rest")), node("ProgressView", "Value" to "0.25")),
                node("ViewThatFits", node("Label", text("Monday")), node("Label", text("Mon")), "Hint" to "Of today", "AutomationId" to "fitting"),
                node("HStack", node("Label", text("Sets")), control("Button", "click", "Text" to "Add"), "Hint" to "Of today", "AutomationId" to "button"),
                node("HStack", node("Label", text("Rounds")), control("Label", "tapped").having(text("More")), "Hint" to "Of today", "AutomationId" to "label"),
                control("HStack", "tapped", "Hint" to "Opens it", "AutomationId" to "both").having(node("Label", text("Run")), control("Button", "click", "Text" to "Stop")),
                node("HStack", node("Label", "TimerStart" to "0", "AutomationId" to "clock"), "Hint" to "Of today", "AutomationId" to "timer"),
            ),
        )

        compose.onNodeWithTag("progress").assertContentDescriptionEquals("Of today")
        compose.onNodeWithText("Goal").assertExists()
        compose.onNode(hasProgressBarRangeInfo(ProgressBarRangeInfo(0.5f, 0f..1f))).assertExists()
        compose.onNodeWithTag("tapped").assertContentDescriptionEquals("Rest, Opens it")
        compose.onNode(hasProgressBarRangeInfo(ProgressBarRangeInfo(0.25f, 0f..1f))).assertExists()
        compose.onNodeWithTag("fitting").assertContentDescriptionEquals("Of today")
        compose.onNodeWithText("Monday").assertExists()
        compose.onNodeWithTag("button").assertContentDescriptionEquals("Of today")
        compose.onNodeWithText("Sets").assertExists()
        compose.onNodeWithText("Add").assertExists()
        compose.onNodeWithTag("label").assertContentDescriptionEquals("Of today")
        compose.onNodeWithText("Rounds").assertExists()
        compose.onNodeWithTag("both").assertContentDescriptionEquals("Run, Stop, Opens it")
        compose.onNodeWithText("Stop").assertExists()
        compose.onNodeWithTag("timer").assertContentDescriptionEquals("Of today")
        compose.onNodeWithTag("clock").assertExists()
    }

    @Test
    fun describedStackWithAButton_namesTheGroup() {
        show(node("HStack", control("Button", "click", "Text" to "Add"), node("Label", text("3")), "Description" to "Sets"))

        compose.onNodeWithContentDescription("Sets").assertExists()
        compose.onNodeWithText("3").assertExists()
        compose.onNodeWithText("Add").performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf("click=null"), sent) }
    }

    @Test
    fun toggle_keepsItsStateWithADescription() {
        show(control("Toggle", "toggled", "IsOn" to "true", "Description" to "Sound"))

        compose.onNodeWithContentDescription("Sound").assertIsOn()
    }

    @Test
    fun progressView_saysHowFarItIs() {
        val progress = node("ProgressView", "Text" to "Goal", "Value" to "0.25")
        show(progress)

        assertEquals(ProgressBarRangeInfo(0.25f, 0f..1f), rangeOf("Goal"))
        compose.runOnIdle { progress.attributes["Value"] = "0.5" }

        assertEquals(ProgressBarRangeInfo(0.5f, 0f..1f), rangeOf("Goal"))
    }

    @Test
    fun picker_hasItsName() {
        show(node("VStack", control("Picker", "selected", "Text" to "Reps", "Items" to "8\n10", "SelectedIndex" to "1")))

        compose.onNodeWithContentDescription("Reps", substring = true).assertExists()
    }

    @Test
    fun textField_keepsItsNameWithAText() {
        val field = control("TextField", "changed", "Text" to "", "Placeholder" to "Name")
        show(field)

        compose.onNode(hasSetTextAction()).performTextReplacement("Run")
        compose.runOnIdle { field.attributes["Text"] = "Run" }

        compose.onNode(hasSetTextAction()).assertContentDescriptionEquals("Name")
        compose.runOnIdle { assertEquals(listOf("changed=Run"), sent) }
    }

    @Test
    fun crownRotation_isTurnedAsASlider() {
        show(crown())

        compose.onNodeWithTag("weight").performSemanticsAction(SemanticsActions.SetProgress) { it(75f) }

        compose.runOnIdle { assertEquals(listOf("changed=75.0"), sent) }
        val semantics = compose.onNodeWithTag("weight").fetchSemanticsNode().config
        assertEquals("75", semantics[SemanticsProperties.StateDescription])
        assertEquals(ProgressBarRangeInfo(75f, 0f..200f, 79), semantics[SemanticsProperties.ProgressBarRangeInfo])
    }

    // TalkBack moves a slider by a twentieth of its range when it has many steps, or by less than one.
    @Test
    fun crownRotation_turnsByAtLeastOneStep() {
        show(crown())

        compose.onNodeWithTag("weight").performSemanticsAction(SemanticsActions.SetProgress) { it(72f) }

        compose.runOnIdle { assertEquals(listOf("changed=70.0"), sent) }
    }

    @Test
    fun disabledCrownRotation_cantBeTurned() {
        show(crown().with("IsEnabled" to "false"))

        val semantics = compose.onNodeWithTag("weight").assertIsNotEnabled().fetchSemanticsNode().config
        assertFalse(SemanticsActions.SetProgress in semantics)
    }

    @Test
    fun ids_areResourceIds() {
        show(node("Label", text("Steps"), "AutomationId" to "steps"))

        val withResourceIds = generateSequence(compose.onNodeWithTag("steps").fetchSemanticsNode()) { it.parent }
        assertTrue(withResourceIds.any { node -> node.config.any { (key, value) -> key.name == "TestTagsAsResourceId" && value == true } })
    }

    private fun crown() = control(
        "DigitalCrownRotation", "changed", "Value" to "72.5", "From" to "0", "Through" to "200", "By" to "2.5", "AutomationId" to "weight",
    )

    private fun rangeOf(name: String) =
        compose.onNodeWithText(name).fetchSemanticsNode().config[SemanticsProperties.ProgressBarRangeInfo]

    private fun SemanticsNodeInteraction.assertTextIs(text: String) =
        assertEquals(text, fetchSemanticsNode().config[SemanticsProperties.Text].joinToString { it.text })

    private fun show(content: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", content, "Route" to "/")))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, name, value -> sent += "$name=$value" })
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg parts: Any) = UiNode(nextId++, type).also { node ->
        for (part in parts) {
            when (part) {
                is UiNode -> node.children += part
                is Pair<*, *> -> node.attributes[part.first as String] = part.second as String
            }
        }
    }

    private fun text(text: String) = node("#text").also { it.text = text }

    private fun control(type: String, event: String, vararg attributes: Pair<String, String>) =
        node(type, *attributes).also { it.events[event] = 1L }

    private fun UiNode.having(vararg parts: UiNode) = also { it.children += parts }

    private fun UiNode.with(vararg values: Pair<String, String>) = also { it.attributes.putAll(values) }
}
