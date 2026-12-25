package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.view.View
import android.view.ViewConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.click
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.height
import androidx.compose.ui.unit.width
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class SteppersTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String?>()

    // Whether the page takes a control's new value.
    private var pageTakesValues = true
    private lateinit var view: View

    @Test
    fun slidersButtons_changeTheValueByOneStep() {
        show(slider(value = "3", maximum = "10", step = "2.5"), node("Label"))

        tap("Increase")
        tap("Increase")
        tap("Decrease")

        assertSent("5.0", "7.5", "5.0")
    }

    @Test
    fun steppersButtons_changeTheValueByOneStep() {
        show(stepper(value = "8"), node("Label"))

        tap("Increase")
        tap("Decrease")
        tap("Decrease")

        assertSent("9.0", "8.0", "7.0")
        compose.onNodeWithText("7", useUnmergedTree = true).assertDoesNotExist()
        assertEquals("7", valueOf("stepper"))
    }

    // The last step to a maximum that isn't on a step is a smaller one, and so is the way back.
    @Test
    fun lastStep_endsAtTheMaximum() {
        show(stepper(value = "6", maximum = "10", step = "3"), node("Label"))

        tap("Increase")
        tap("Increase")
        compose.onNodeWithContentDescription("Increase").assertIsNotEnabled()
        tap("Decrease")

        assertSent("9.0", "10.0", "9.0")
    }

    @Test
    fun buttons_atTheEndsOfTheRange_areDisabled() {
        show(slider(value = "0", maximum = "5"), node("Label"))

        compose.onNodeWithContentDescription("Decrease").assertIsNotEnabled()
        compose.onNodeWithContentDescription("Increase").assertIsEnabled()
    }

    @Test
    fun disabledControls_cannotBeChanged() {
        show(slider("3").with("IsEnabled", "false"), stepper("8").with("IsEnabled", "false"))

        control("slider").assertIsNotEnabled()
        val semantics = control("stepper").assertIsNotEnabled().fetchSemanticsNode().config
        assertFalse(SemanticsActions.SetProgress in semantics)
        turn(2)

        assertSent()
    }

    // A range of one value has no step.
    @Test
    fun emptyRange_isDisabled() {
        show(slider("5", minimum = "5", maximum = "5"), stepper("5", minimum = "5", maximum = "5"))

        compose.waitForIdle()

        assertSent()
        assertEquals("5", valueOf("slider"))
    }

    @Test
    fun crown_onAPageThatDoesNotScroll_turnsTheOnlyControl() {
        show(slider("3"), node("Label"))

        turn(2)
        turn(-1)

        assertSent("5.0", "4.0")
    }

    @Test
    fun crown_inAList_turnsTheControlThatWasTouched() {
        show(node("List", slider("3"), stepper("8")))

        turn(1)
        assertSent()

        compose.onNodeWithTag("stepper").performTouchInput { click() }
        turn(1)
        assertSent("9.0")
    }

    // C#'s answers to the first steps of a quick turn come after its last ones.
    @Test
    fun lateAnswer_whileTheCrownTurns_doesNotSetTheValueBack() {
        val slider = slider("0", maximum = "20")
        pageTakesValues = false
        show(slider, node("Label"))
        compose.waitForIdle()
        compose.mainClock.autoAdvance = false

        turn(3)
        turn(3)
        answer(slider, "3")
        turn(3)
        assertSent("3.0", "6.0", "9.0")
        assertEquals("9", valueOf("slider"))

        answer(slider, "9")
        rest()
        assertEquals("9", valueOf("slider"))
    }

    @Test
    fun refusedValue_goesBackOnceTheCrownRests() {
        pageTakesValues = false
        show(stepper("8"), node("Label"))
        compose.waitForIdle()
        compose.mainClock.autoAdvance = false

        turn(2)
        assertEquals("10", valueOf("stepper"))
        rest()

        assertEquals("8", valueOf("stepper"))
    }

    @Test
    fun heldButton_goesOn() {
        show(stepper("8", maximum = "11"), node("Label"))

        val button = compose.onNodeWithContentDescription("Increase")
        button.performTouchInput { down(center) }
        compose.mainClock.advanceTimeBy(400)
        assertSent()
        compose.mainClock.advanceTimeBy(1000)
        button.performTouchInput { up() }

        assertSent("9.0", "10.0", "11.0")
        compose.mainClock.advanceTimeBy(1000)
        tap("Decrease")
        assertSent("9.0", "10.0", "11.0", "10.0")
    }

    @Test
    fun heldButton_letGoAfterAStep_doesNotStepOnceMore() {
        show(stepper("8"), node("Label"))

        val button = compose.onNodeWithContentDescription("Increase")
        button.performTouchInput { down(center) }
        compose.mainClock.advanceTimeBy(540)
        button.performTouchInput { up() }
        assertSent("9.0")

        tap("Increase")
        assertSent("9.0", "10.0")
    }

    @Test
    fun talkBack_changesTheValueLikeASliders() {
        show(slider("72.5", maximum = "200", step = "2.5").with("Description", "Weight"), node("Label"))

        control("slider").assertContentDescriptionEquals("Weight").performSemanticsAction(SemanticsActions.SetProgress) { it(75f) }

        assertSent("75.0")
        assertEquals("75", valueOf("slider"))
        assertEquals(ProgressBarRangeInfo(75f, 0f..200f, 79), control("slider").fetchSemanticsNode().config[SemanticsProperties.ProgressBarRangeInfo])
    }

    @Test
    @Config(qualifiers = "sk")
    fun value_isWrittenInTheWatchsLanguage() {
        show(stepper("1.5"), node("Label"))

        assertEquals("1,5", valueOf("stepper"))
    }

    @Test
    fun stepper_aloneOnAPage_fillsIt() {
        show(stepper("8"))

        val increase = bounds("Increase")
        val decrease = bounds("Decrease")
        assertTrue(increase.bottom < 80.dp && decrease.top > 140.dp)
        compose.onNodeWithTag("stepper").getUnclippedBoundsInRoot().let { assertEquals(227.dp to 227.dp, it.width to it.height) }
        tap("Increase")
        turn(2)
        assertSent("9.0", "11.0")
    }

    @Test
    fun stepper_withSomethingElseOnThePage_isARow() {
        show(stepper("8"), node("ToolbarItem").with("Text", "Save").with("Placement", "Primary"))

        assertEquals(bounds("Increase").top, bounds("Decrease").top)
    }

    @Test
    fun stepper_withASizeOfItsOwn_isARow() {
        show(stepper("8").with("WidthRequest", "160"))

        assertEquals(bounds("Increase").top, bounds("Decrease").top)
        assertEquals(160.dp, control("stepper").getUnclippedBoundsInRoot().width)
    }

    @Test
    fun screensEdge_showsTheLevelWhileTheCrownTurns() {
        show(slider("9"), node("Label"))
        assertFalse(isLevelShown())
        compose.mainClock.autoAdvance = false

        turn(1)
        compose.mainClock.advanceTimeBy(500)
        assertTrue(isLevelShown())

        compose.mainClock.advanceTimeBy(2000)
        assertFalse(isLevelShown())
    }

    // These ask their children for their size before they measure them.
    @Test
    fun slider_inLayoutsThatAskForItsSize_isShown() {
        show(
            node("VStack", node("ViewThatFits", slider("1"), node("Label")), node("Spacer")),
            node("Grid", node("GridRow", stepper("2"))),
            node("HStack", node("VStack", node("Label")), node("Slider").tagged("other").with("Maximum", "5")),
        )

        listOf("slider", "stepper", "other").forEach { assertTrue(control(it).getUnclippedBoundsInRoot().width > 60.dp) }
    }

    @Test
    fun slider_inARow_takesTheWidthThatIsLeft() {
        show(node("HStack", node("Label", text("Volume")).tagged("label"), slider("3")))

        val label = control("label").getUnclippedBoundsInRoot()
        val slider = control("slider").getUnclippedBoundsInRoot()
        assertTrue(slider.left > label.right)
        assertTrue(slider.right > 200.dp)
    }

    private fun isLevelShown(): Boolean {
        val bitmap = Bitmap.createBitmap(454, 454, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(bitmap)) }
        return (4..24).any { x -> Color.red(bitmap.getPixel(x, 227)) > 40 }
    }

    private fun tap(description: String) {
        compose.onNodeWithContentDescription(description).performTouchInput { click() }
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

    private fun answer(node: UiNode, value: String) {
        compose.runOnIdle { node.attributes["Value"] = value }
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
    }

    private fun rest() {
        compose.mainClock.advanceTimeBy(600)
        compose.waitForIdle()
    }

    private fun assertSent(vararg expected: String) {
        compose.waitForIdle()
        assertEquals(expected.toList(), sent)
    }

    private fun valueOf(tag: String): String = control(tag).fetchSemanticsNode().config[SemanticsProperties.StateDescription]

    private fun control(tag: String): SemanticsNodeInteraction = compose.onNodeWithTag(tag)

    private fun bounds(description: String) = compose.onNodeWithContentDescription(description).getUnclippedBoundsInRoot()

    private fun show(vararg content: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", *content).with("Route", "/")))
        compose.setContent {
            view = LocalView.current
            WatchiousScreen(root, error = null, onDismissError = {}) { id, _, value ->
                sent += value
                if (pageTakesValues && value != null) {
                    steppers.getValue(id).attributes["Value"] = value
                }
            }
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun slider(value: String, minimum: String = "0", maximum: String = "10", step: String = "1") =
        node("Slider").tagged("slider").with("Value", value).with("Minimum", minimum).with("Maximum", maximum).with("Step", step).on("changed")

    private fun stepper(value: String, minimum: String = "0", maximum: String = "30", step: String = "1") =
        node("Stepper").tagged("stepper").with("Value", value).with("Minimum", minimum).with("Maximum", maximum).with("Increment", step).on("changed")

    private fun text(text: String) = node(UiNode.TEXT_TYPE).also { it.text = text }

    private fun UiNode.tagged(tag: String) = with("AutomationId", tag)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }

    private val steppers = mutableMapOf<Long, UiNode>()

    private fun UiNode.on(name: String) = also {
        events[name] = id * 100L
        steppers[id * 100L] = this
    }
}
