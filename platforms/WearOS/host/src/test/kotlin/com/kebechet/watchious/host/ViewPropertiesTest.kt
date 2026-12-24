package com.kebechet.watchious.host

import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// What the pictures of the golden file "view" can't show.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class ViewPropertiesTest {
    @get:Rule
    val compose = createComposeRule()

    private val dispatched = mutableListOf<Long>()

    @Test
    fun controlsInADisabledOne_areDisabled() {
        val group = node("VStack", node("HStack", button("Add")), textField("Name"), attributes = mapOf("IsEnabled" to "false"))
        show(group)

        compose.onNode(hasText("Add") and hasClickAction()).assertIsNotEnabled().performTouchInput { click() }
        compose.onNodeWithText("Name").assertIsNotEnabled()
        compose.runOnIdle { assertEquals(emptyList<Long>(), dispatched) }

        compose.runOnIdle { group.attributes.remove("IsEnabled") }

        compose.onNode(hasSetTextAction()).assertIsEnabled()
        compose.onNode(hasText("Add") and hasClickAction()).assertIsEnabled().performTouchInput { click() }
        compose.runOnIdle { assertEquals(listOf(CLICK), dispatched) }
    }

    @Test
    fun inputTransparentControl_isNotClicked() {
        val group = node("VStack", button("Add"), attributes = mapOf("InputTransparent" to "true"))
        show(group)

        compose.onNodeWithText("Add").performTouchInput { click() }
        compose.runOnIdle { assertEquals(emptyList<Long>(), dispatched) }

        compose.runOnIdle { group.attributes.remove("InputTransparent") }
        compose.onNodeWithText("Add").performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf(CLICK), dispatched) }
    }

    @Test
    fun inputTransparentControl_letsWhatIsAroundItScroll() {
        val first = button("First", mapOf("InputTransparent" to "true", "HeightRequest" to "150"))
        show(node("ScrollView", first, *Array(3) { button("Row $it") }, button("Last")))

        repeat(3) { compose.onNodeWithText(if (it == 0) "First" else "Row $it").performTouchInput { swipeUp() } }

        compose.onNodeWithText("Last").assertIsDisplayed()
        compose.runOnIdle { assertEquals(emptyList<Long>(), dispatched) }
    }

    @Test
    fun requestedSize_isNoLargerThanTheSpace() {
        show(node("VStack", button("Small", mapOf("WidthRequest" to "60", "HeightRequest" to "30")), button("Wide", mapOf("WidthRequest" to "500"))))

        compose.onNodeWithText("Small").assertWidthIsEqualTo(60.dp).assertHeightIsEqualTo(30.dp)
        val width = compose.onNodeWithText("Wide").fetchSemanticsNode().boundsInRoot.width / compose.density.density
        assert(width in 100f..227f) { "It is $width dp wide." }
    }

    @Test
    fun invisibleControl_comesBack() {
        val add = button("Add", mapOf("IsVisible" to "false"))
        show(node("VStack", add))

        compose.onNodeWithText("Add").assertDoesNotExist()
        compose.runOnIdle { add.attributes.remove("IsVisible") }

        compose.onNodeWithText("Add").assertIsDisplayed()
    }

    private fun show(content: UiNode) {
        val page = node("Page", content, attributes = mapOf("Route" to "/"))
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> dispatched += handler })
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode, attributes: Map<String, String> = emptyMap()) =
        UiNode(nextId++, type).also {
            it.children.addAll(children)
            it.attributes.putAll(attributes)
        }

    private fun button(text: String, attributes: Map<String, String> = emptyMap()) =
        node("Button", attributes = attributes + ("Text" to text)).also { it.events["click"] = CLICK }

    private fun textField(text: String) = node("TextField", attributes = mapOf("Text" to text)).also { it.events["changed"] = 8L }

    private companion object {
        const val CLICK = 7L
    }
}
