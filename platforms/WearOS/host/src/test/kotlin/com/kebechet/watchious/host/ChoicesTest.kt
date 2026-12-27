package com.kebechet.watchious.host

import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// CheckBox and RadioButton (https://github.com/Kebechet/Watchious/issues/130).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class ChoicesTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun tapOnACheckBox_asksForTheOppositeAndWaitsForThePage() {
        val monday = choice("CheckBox", "Text" to "Monday", "IsChecked" to "false")
        show(monday)

        compose.onNodeWithText("Monday").assertIsOff().performClick()

        compose.runOnIdle { assertEquals(listOf("toggled=true"), sent) }
        compose.onNodeWithText("Monday").assertIsOff()
        compose.runOnIdle { monday.attributes["IsChecked"] = "true" }
        compose.onNodeWithText("Monday").assertIsOn().performClick()
        compose.runOnIdle { assertEquals(listOf("toggled=true", "toggled=false"), sent) }
    }

    @Test
    fun tapOnARadioButton_choosesItAlsoWhenItIsChosen() {
        show(choice("RadioButton", "Text" to "Miles", "IsChecked" to "false"), choice("RadioButton", "Text" to "Feet", "IsChecked" to "true"))

        compose.onNodeWithText("Miles").assertIsNotSelected().performClick()
        compose.onNodeWithText("Feet").assertIsSelected().performClick()

        compose.runOnIdle { assertEquals(listOf("toggled=true", "toggled=true"), sent) }
    }

    @Test
    fun choiceWithAClick_hasTwoParts() {
        for ((type, isMark) in listOf("CheckBox" to isToggleable(), "RadioButton" to isSelectable())) {
            nodes.children.clear()
            nodes.children += choice(type, "Text" to "Alarm", "IsChecked" to "false").also { it.events["click"] = 1L }
            show()

            compose.onNodeWithText("Alarm").performClick()
            compose.runOnIdle { assertEquals(type, listOf("click=null"), sent) }
            compose.onNode(isMark and hasContentDescription("Alarm")).performClick()
            compose.runOnIdle { assertEquals(type, listOf("click=null", "toggled=true"), sent) }
            sent.clear()
        }
    }

    @Test
    fun descriptionOfAChoiceWithTwoParts_isTheNameOfBoth() {
        show(choice("CheckBox", "Text" to "7:00", "Description" to "Alarm at 7", "Hint" to "Opens it").also { it.events["click"] = 1L })

        compose.onNodeWithText("7:00").assertDoesNotExist()
        compose.onNode(hasContentDescription("Alarm at 7, Opens it") and hasRole(Role.Button)).assertIsEnabled()
        compose.onNode(hasContentDescription("Alarm at 7") and isToggleable()).assertIsOff()
    }

    @Test
    fun description_replacesTheTextOfAWholeRow() {
        show(choice("CheckBox", "Text" to "Mon", "Description" to "Monday", "IsChecked" to "true"), choice("RadioButton", "Text" to "mi", "Description" to "Miles"))

        compose.onNodeWithContentDescription("Monday").assertIsOn()
        compose.onNodeWithContentDescription("Miles").assertIsNotSelected()
        compose.onNodeWithText("Mon").assertDoesNotExist()
        compose.onNodeWithText("mi").assertDoesNotExist()
    }

    @Test
    fun disabledChoice_takesNoTaps() {
        show(
            choice("CheckBox", "Text" to "Monday", "IsEnabled" to "false"),
            choice("CheckBox", "Text" to "Alarm", "IsEnabled" to "false").also { it.events["click"] = 1L },
            choice("RadioButton", "Text" to "Miles", "IsEnabled" to "false"),
        )

        for (text in listOf("Monday", "Alarm", "Miles")) {
            compose.onNode(hasText(text)).assertIsNotEnabled().performClick()
        }
        compose.onNode(hasContentDescription("Alarm")).assertIsNotEnabled().performClick()

        compose.runOnIdle { assertEquals(emptyList<String>(), sent) }
    }

    private fun hasRole(role: Role) = SemanticsMatcher.expectValue(SemanticsProperties.Role, role)

    private var isShown = false
    private val nodes = UiNode(1, "VStack")

    private fun show(vararg choices: UiNode) {
        nodes.children += choices
        if (isShown) {
            return
        }

        isShown = true
        val page = UiNode(2, "Page").also {
            it.attributes["Route"] = "/"
            it.children += nodes
        }
        val navigation = UiNode(3, "NavigationStack").also { it.children += page }
        val root = UiNode(0, "#root").also { it.children += navigation }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, name, value -> sent += "$name=$value" })
        }
    }

    private var lastId = 3

    private fun choice(type: String, vararg attributes: Pair<String, String>): UiNode = UiNode(++lastId, type).also {
        it.attributes.putAll(attributes)
        it.events["toggled"] = 1L
    }
}
