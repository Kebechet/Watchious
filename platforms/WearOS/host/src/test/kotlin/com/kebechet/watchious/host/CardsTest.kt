package com.kebechet.watchious.host

import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assert
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertHasClickAction
import androidx.compose.ui.test.assertHasNoClickAction
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.click
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.height
import androidx.compose.ui.unit.width
import org.junit.Assert.assertEquals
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
internal class CardsTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun cardWithAnOnClick_isAButtonWithAllItsTexts() {
        show(card("card", label("5 km")).with("Title", "Morning run").with("Subtitle", "Today").on("click"))

        control("card").assertHasClickAction().assert(isButton).assertTextEquals("Morning run", "5 km", "Today")
        control("card").performTouchInput { click() }

        assertSent("card click")
    }

    @Test
    fun cardWithoutAnOnClick_isOneTextAndNoButton() {
        show(card("card", label("5 km")).with("Title", "Morning run"))

        control("card").assertHasNoClickAction().assertTextEquals("Morning run", "5 km")
    }

    @Test
    fun click_onAButtonInACard_isTheButtons() {
        show(card("card", button("Go")).with("Title", "Forest").on("click"))

        control("Go").performTouchInput { click() }

        assertSent("Go click")
    }

    @Test
    fun disabledCard_cannotBeClicked() {
        show(card("card").with("Title", "Lake").with("IsEnabled", "false").on("click"))

        control("card").assertIsNotEnabled().performTouchInput { click() }

        assertSent()
    }

    @Test
    fun description_isSaidInsteadOfTheTexts() {
        show(card("card", label("5 km")).with("Title", "Morning run").with("Description", "Your last run"))

        control("card").assertContentDescriptionEquals("Your last run").assert(SemanticsMatcher.keyNotDefined(SemanticsProperties.Text))
    }

    @Test
    fun hint_isSaidAfterTheTexts() {
        show(card("card", label("5 km")).with("Title", "Morning run").with("Hint", "Opens it").on("click"))

        control("card").assertContentDescriptionEquals("Morning run, 5 km, Opens it")
    }

    @Test
    fun children_areAtTheStartUnlessTheyHaveOptions() {
        show(card("card", label("5 km").tagged("start"), label("Today").tagged("end").with("HorizontalOptions", "End")))

        val card = bounds("card")
        assertEquals(12f, (bounds("start").left - card.left).value, 1f)
        assertEquals(12f, (card.right - bounds("end").right).value, 1f)
    }

    @Test
    fun cardsSideBySide_shareTheWidthAndKeepTheirHeights() {
        show(node("HStack", card("one").with("Title", "142"), card("other").with("Title", "5.2").with("MinimumHeightRequest", "90")))

        assertEquals(bounds("one").width.value, bounds("other").width.value, 1f)
        assertEquals(64f, bounds("one").height.value, 1f)
        assertEquals(90f, bounds("other").height.value, 1f)
    }

    @Test
    fun cardWithoutAnOnClick_isAsWideAsOneWithIt() {
        show(node("VStack", card("text").with("Title", "Lake"), card("button").with("Title", "Lake").on("click")))

        assertTrue(bounds("text").width > 180.dp)
        assertEquals(bounds("button").width, bounds("text").width)
        assertEquals(bounds("button").height, bounds("text").height)
    }

    private val isButton = SemanticsMatcher.expectValue(SemanticsProperties.Role, Role.Button)

    private fun assertSent(vararg expected: String) {
        compose.waitForIdle()
        assertEquals(expected.toList(), sent)
    }

    private fun control(tag: String): SemanticsNodeInteraction = compose.onNodeWithTag(tag)

    private fun bounds(tag: String) = compose.onNodeWithTag(tag, useUnmergedTree = true).getUnclippedBoundsInRoot()

    private fun show(content: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", content).with("Route", "/")))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}) { id, name, _ -> sent += "${tags[id]} $name" }
        }
    }

    private var nextId = 0

    // Which control an event id belongs to.
    private val tags = mutableMapOf<Long, String?>()

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun card(tag: String, vararg content: UiNode) = node("Card", *content).tagged(tag)

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").with("Text", text).tagged(text).on("click")

    private fun UiNode.tagged(tag: String) = with("AutomationId", tag)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }

    private fun UiNode.on(name: String) = also {
        events[name] = id * 100L
        tags[id * 100L] = attributes["AutomationId"]
    }
}
