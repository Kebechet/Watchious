package com.kebechet.watchious.host

import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertContentDescriptionEquals
import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.click
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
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
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class ButtonsTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun button_saysBothTexts() {
        val button = show(button("Text" to "Start run", "SecondaryText" to "5 km", "Icon" to "Play"))

        button.assertTextEquals("Start run", "5 km")
        button.performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf("click=null"), sent) }
    }

    @Test
    fun hintedButton_saysBothTextsFirst() {
        show(button("Text" to "Start run", "SecondaryText" to "5 km", "Hint" to "Uses GPS")).assertContentDescriptionEquals("Start run, 5 km, Uses GPS")
    }

    @Test
    fun buttonWithOnlyAnIcon_saysTheIconsName() {
        show(button("Icon" to "ChevronLeft")).assertContentDescriptionEquals("Chevron left")
    }

    @Test
    fun compactButtonWithOnlyAnIcon_saysTheIconsName() {
        show(button("Icon" to "Plus", "Size" to "Compact")).assertContentDescriptionEquals("Plus")
    }

    @Test
    fun iconButton_saysTheIconsName() {
        val button = show(button("Icon" to "ChevronLeft", type = "IconButton"))

        button.assertContentDescriptionEquals("Chevron left")
        button.performTouchInput { click() }

        compose.runOnIdle { assertEquals(listOf("click=null"), sent) }
    }

    @Test
    fun iconButton_saysItsDescriptionInstead() {
        show(button("Icon" to "Plus", "Description" to "Add a set", type = "IconButton")).assertContentDescriptionEquals("Add a set")
    }

    @Test
    fun iconButton_hasTheSizeOfItsOneSide() {
        show(button("Icon" to "Plus", "WidthRequest" to "40", type = "IconButton")).assertWidthIsEqualTo(40.dp).assertHeightIsEqualTo(40.dp)
    }

    @Test
    fun compactButton_isAsWideAsItsText() {
        val width = show(button("Text" to "Undo", "Size" to "Compact")).getUnclippedBoundsInRoot().width

        assertTrue("$width", width < 100.dp)
    }

    @Test
    fun compactButton_canFillTheWidth() {
        val width = show(button("Text" to "Undo", "Size" to "Compact", "HorizontalOptions" to "Fill")).getUnclippedBoundsInRoot().width

        assertTrue("$width", width > 180.dp)
    }

    @Test
    fun disabledIconButton_cannotBeClicked() {
        val button = show(button("Icon" to "Plus", "IsEnabled" to "false", type = "IconButton"))

        button.assertIsNotEnabled()
        button.performTouchInput { click() }

        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    private fun show(button: UiNode): SemanticsNodeInteraction {
        val root = node("#root", node("NavigationStack", node("Page", node("VStack", button), "Route" to "/")))
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, name, value -> sent += "$name=$value" })
        }
        return compose.onNodeWithTag("button")
    }

    private var nextId = 0

    private fun button(vararg attributes: Pair<String, String>, type: String = "Button") =
        node(type, *attributes, "AutomationId" to "button").also { it.events["click"] = 1L }

    private fun node(type: String, vararg parts: Any) = UiNode(nextId++, type).also { node ->
        for (part in parts) {
            when (part) {
                is UiNode -> node.children += part
                is Pair<*, *> -> node.attributes[part.first as String] = part.second as String
            }
        }
    }
}
