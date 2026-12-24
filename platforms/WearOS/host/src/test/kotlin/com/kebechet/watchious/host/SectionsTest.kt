package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assert
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.StateRestorationTester
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// What the pictures of the golden file "sections" can't show.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class SectionsTest {
    @get:Rule
    val compose = createComposeRule()

    private val dispatched = mutableListOf<Long>()

    @Test
    fun header_isAHeadingForTalkBack() {
        show(node("List", node("Section", header("Today"), link("Units")), node("Section", header("Earlier"), link("Goal"))))

        compose.onNodeWithText("Today").assert(isHeading)
        compose.onNodeWithText("Earlier").assert(isHeading)
    }

    @Test
    fun rowsOfADisabledSection_areDisabled() {
        val section = node("Section", link("Units"), attributes = mapOf("IsEnabled" to "false"))
        show(node("List", node("Section", link("Goal")), section))

        compose.onNodeWithText("Goal").assertIsEnabled()
        compose.onNodeWithText("Units").assertIsNotEnabled().performTouchInput { click() }
        compose.runOnIdle { assertEquals(emptyList<Long>(), dispatched) }

        compose.runOnIdle { section.attributes.remove("IsEnabled") }

        compose.onNodeWithText("Units").assertIsEnabled().performTouchInput { click() }
        compose.runOnIdle { assertEquals(listOf(CLICK), dispatched) }
    }

    @Test
    fun invisibleSection_comesBackWithItsHeader() {
        val section = node("Section", header("Today"), link("Units"), attributes = mapOf("IsVisible" to "false"))
        show(node("List", section, link("Goal")))

        compose.onNodeWithText("Today").assertDoesNotExist()
        compose.onNodeWithText("Units").assertDoesNotExist()

        compose.runOnIdle { section.attributes.remove("IsVisible") }

        compose.onNodeWithText("Today").assertIsDisplayed()
        compose.onNodeWithText("Units").assertIsDisplayed()
    }

    @Test
    fun rowsOfASection_comeAndGo() {
        val section = node("Section", header("Today"), link("Units"))
        show(node("List", section))

        compose.runOnIdle { section.children.add(1, link("Goal")) }
        compose.onNodeWithText("Goal").assertIsDisplayed()

        compose.runOnIdle { section.children.removeAt(1) }
        compose.onNodeWithText("Goal").assertDoesNotExist()
        compose.onNodeWithText("Units").assertIsDisplayed()
    }

    @Test
    fun rowsThatComeLater_leaveTheListAtItsTop() {
        val section = node("Section", header("Today"), footer("Loaded"))
        show(node("List", section))

        compose.runOnIdle { section.children.addAll(1, List(5) { link("Row $it") }) }

        compose.onNodeWithText("Today").assertIsDisplayed()
        compose.onNodeWithText("Row 0").assertIsDisplayed()
    }

    @Test
    fun rowsThatComeAboveTheMiddle_leaveAScrolledListWhereItIs() {
        val section = node("Section", *Array(9) { link("Row $it") })
        show(node("List", section))
        compose.onNodeWithText("Row 1").performTouchInput { swipeUp() }
        compose.waitForIdle()
        val top = compose.onNodeWithText("Row 3").fetchSemanticsNode().boundsInRoot.top

        compose.runOnIdle { section.children.add(0, link("New")) }
        compose.waitForIdle()

        assertEquals(top, compose.onNodeWithText("Row 3").fetchSemanticsNode().boundsInRoot.top, 1f)
    }

    @Test
    fun scrolledList_isWhereItWasWhenItIsDrawnAnew() {
        val restoration = StateRestorationTester(compose)
        val root = root(node("List", node("Section", *Array(9) { link("Row $it") })))
        restoration.setContent { Screen(root) }
        compose.onNodeWithText("Row 1").performTouchInput { swipeUp() }
        compose.waitForIdle()
        val top = compose.onNodeWithText("Row 3").fetchSemanticsNode().boundsInRoot.top

        restoration.emulateSavedInstanceStateRestore()

        assertEquals(top, compose.onNodeWithText("Row 3").fetchSemanticsNode().boundsInRoot.top, 1f)
    }

    @Test
    fun labeledContent_isReadAsOne() {
        val row = node("LabeledContent", attributes = mapOf("Text" to "Distance", "Value" to "5.2 km"))
        show(node("List", row))

        compose.onNode(hasText("Distance") and hasText("5.2 km")).assertIsDisplayed()
    }

    private val isHeading = SemanticsMatcher.keyIsDefined(SemanticsProperties.Heading)

    private fun show(content: UiNode) {
        val root = root(content)
        compose.setContent { Screen(root) }
    }

    private fun root(content: UiNode) =
        node("#root", node("NavigationStack", node("Page", content, attributes = mapOf("Route" to "/"))))

    @Composable
    private fun Screen(root: UiNode) {
        WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> dispatched += handler })
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode, attributes: Map<String, String> = emptyMap()) =
        UiNode(nextId++, type).also {
            it.children.addAll(children)
            it.attributes.putAll(attributes)
        }

    private fun header(text: String) = node("SectionHeader", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun footer(text: String) = node("SectionFooter", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun link(text: String) = node("NavigationLink", attributes = mapOf("Text" to text)).also { it.events["click"] = CLICK }

    private companion object {
        const val CLICK = 7L
    }
}
