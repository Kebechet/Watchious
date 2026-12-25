package com.kebechet.watchious.host

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assert
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.click
import androidx.compose.ui.test.doubleClick
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.longClick
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class GesturesTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun tap_betweenWhatIsInAStack_isTheStacks() {
        show(stack(label("5 km"), node("Spacer"), label("Today")).on("tapped"))

        control().performTouchInput { click() }

        assertSent("stack tapped")
    }

    @Test
    fun tap_onAButtonInAStack_isTheButtons() {
        show(stack(button("Go")).on("tapped", "longpressed"))

        control("Go").performTouchInput { click() }

        assertSent("Go click")
    }

    @Test
    fun doubleTap_needsTwoTapsInARow() {
        show(stack(label("5 km")).on("tapped").with("NumberOfTapsRequired", "2"))

        control().performTouchInput { click() }
        compose.mainClock.advanceTimeBy(1000)
        control().performTouchInput { click() }
        compose.mainClock.advanceTimeBy(1000)
        assertSent()

        control().performTouchInput { doubleClick() }
        assertSent("stack tapped")
    }

    @Test
    fun tap_ofAFingerThatMoves_isNone() {
        show(stack(label("5 km")).on("tapped"))

        swipe(movement = Offset(-100f, 0f))

        assertSent()
    }

    @Test
    fun longPress_isNoTap() {
        show(stack(label("5 km")).on("tapped", "longpressed"))

        control().performTouchInput { longClick() }

        assertSent("stack longpressed")
    }

    @Test
    fun longPress_onAButton_isNoClick() {
        show(stack(button("Go")).on("longpressed"))

        control("Go").performTouchInput { longClick() }

        assertSent("stack longpressed")
    }

    @Test
    fun longPress_onControlsInEachOther_isTheInnerOnes() {
        show(stack(label("Photo").tagged("photo").on("longpressed")).on("tapped", "longpressed"))

        control("photo").performTouchInput { longClick() }
        assertSent("photo longpressed")

        control("photo").performTouchInput { click() }
        assertSent("photo longpressed", "stack tapped")
    }

    @Test
    fun longPress_ofAFingerThatMoves_isNone() {
        show(stack(label("5 km")).on("longpressed"))

        control().performTouchInput { swipe(center, center + Offset(120f, 0f), durationMillis = 1000) }

        assertSent()
    }

    @Test
    fun swipe_isSentWithItsDirectionAndPressesNothing() {
        show(stack(button("Go")).on("tapped", "longpressed", "swiped"))

        swipe("Go", Offset(-100f, 10f))
        swipe("Go", Offset(10f, -100f))
        swipe("Go", Offset(10f, 100f))

        assertSent("stack swiped Left", "stack swiped Up", "stack swiped Down")
    }

    @Test
    fun swipe_thatIsShortOrComesBack_isNone() {
        show(stack(label("5 km")).on("swiped"))

        swipe(movement = Offset(-30f, 0f))
        control().performTouchInput {
            down(center)
            repeat(10) { moveBy(Offset(-12f, 0f)) }
            repeat(9) { moveBy(Offset(12f, 0f)) }
            up()
        }

        assertSent()
    }

    @Test
    fun swipe_onAPageThatScrolls_scrollsUpAndDown() {
        val rows = (1..20).map { label("Row $it") }.toTypedArray()
        show(node("ScrollView", node("VStack", stack(label("5 km")).on("swiped"), *rows)))
        val top = control().fetchSemanticsNode().positionInRoot.y

        swipe(movement = Offset(0f, -100f))
        assertSent()
        assertNotEquals(top, control().fetchSemanticsNode().positionInRoot.y)

        swipe(movement = Offset(0f, 100f))
        swipe(movement = Offset(-100f, 0f))
        assertSent("stack swiped Left")
    }

    @Test
    fun swipeToTheRight_onAnOpenedPage_goesBack() {
        val first = page(label("First"))
        show(first, page(stack(label("5 km")).on("swiped")))

        swipe(movement = Offset(-150f, 0f))
        assertSent("stack swiped Left")

        control().performTouchInput { swipe(centerLeft.copy(x = width * 0.03f), centerRight, durationMillis = 100) }
        compose.waitForIdle()
        assertSent("stack swiped Left", "back 1")
    }

    @Test
    fun swipeToTheRight_onAPageThatIsNotLeft_isSent() {
        show(page(label("First")), page(stack(label("5 km")).on("swiped")).with("IsBackEnabled", "false"))

        swipe(movement = Offset(150f, 0f))

        assertSent("stack swiped Right")
    }

    @Test
    fun swipe_inTabsBesideEachOther_turnsTheTab() {
        val tabs = node("TabView", node("Tab", stack(label("5 km")).on("swiped")), node("Tab", label("Second")))
        show(tabs.with("Style", "HorizontalPage").on("tabselected"))

        control().performTouchInput { swipe(centerRight, centerLeft, durationMillis = 100) }
        compose.waitForIdle()

        assertEquals(emptyList<String>(), sent.filter { "swiped" in it })
    }

    @Test
    fun disabledControl_listensToNothing() {
        show(node("VStack", stack(label("5 km")).on("tapped", "longpressed", "swiped")).with("IsEnabled", "false"))

        control().performTouchInput { click() }
        control().performTouchInput { longClick() }
        swipe(movement = Offset(-100f, 0f))

        assertSent()
        control().assertIsNotEnabled()
    }

    @Test
    fun screenReader_findsAButtonWithBothActions() {
        show(stack(label("5 km"), label("Today")).on("tapped", "longpressed").with("Description", "Run"))

        control().assert(SemanticsMatcher.expectValue(SemanticsProperties.Role, Role.Button)).assertContentDescriptionEquals("Run")
        control().performSemanticsAction(SemanticsActions.OnClick)
        control().performSemanticsAction(SemanticsActions.OnLongClick)

        assertSent("stack tapped", "stack longpressed")
    }

    private fun assertSent(vararg expected: String) {
        compose.waitForIdle()
        assertEquals(expected.toList(), sent)
    }

    private fun swipe(tag: String = "stack", movement: Offset) {
        control(tag).performTouchInput { swipe(center, center + movement, durationMillis = 100) }
    }

    private fun control(tag: String = "stack"): SemanticsNodeInteraction = compose.onNodeWithTag(tag, useUnmergedTree = true)

    private fun show(vararg content: UiNode) {
        val pages = if (content.first().type == "Page") content else arrayOf(page(*content))
        val root = node("#root", node("NavigationStack", *pages).on("back"))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}) { id, name, value ->
                sent += listOfNotNull(tags[id], name, value).joinToString(" ")
            }
        }
    }

    private var nextId = 0

    // Which control an event id belongs to.
    private val tags = mutableMapOf<Long, String?>()

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun page(vararg content: UiNode) = node("Page", *content).with("Route", "/$nextId")

    private fun stack(vararg content: UiNode) =
        node("HStack", *content).tagged("stack").with("WidthRequest", "150").with("HeightRequest", "60")

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").with("Text", text).tagged(text).on("click")

    private fun UiNode.tagged(tag: String) = with("AutomationId", tag)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }

    private fun UiNode.on(vararg names: String) = also {
        names.forEach { name ->
            events[name] = id * 100L + events.size
            tags[events.getValue(name)] = attributes["AutomationId"]
        }
    }
}
