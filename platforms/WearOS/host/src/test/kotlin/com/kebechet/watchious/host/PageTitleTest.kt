package com.kebechet.watchious.host

import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assert
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// https://github.com/Kebechet/Watchious/issues/113
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class PageTitleTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun titleOfAPageWithAList_isAHeadingAboveItsRows() = isAHeadingAbove("List")

    @Test
    fun titleOfAPageWithAScrollView_isAHeadingAboveItsContent() = isAHeadingAbove("ScrollView")

    @Test
    fun changedTitle_changesTheShownOne() {
        val page = show("List")

        compose.runOnIdle { page.attributes["Title"] = "This week" }
        compose.onNodeWithText("This week").assertIsDisplayed()
        compose.onNodeWithText("Workouts").assertDoesNotExist()

        compose.runOnIdle { page.attributes.remove("Title") }
        compose.onNodeWithText("This week").assertDoesNotExist()
        compose.onNodeWithText("Run").assertIsDisplayed()
    }

    // Without native graphics every character is one pixel wide, so no title would need a second line.
    @GraphicsMode(GraphicsMode.Mode.NATIVE)
    @Test
    fun titleThatGetsHigher_leavesTheListAtItsTop() {
        val page = show("List")
        val top = compose.onNodeWithText("Workouts").getUnclippedBoundsInRoot().top

        compose.runOnIdle { page.attributes["Title"] = LONG_TITLE }

        val title = compose.onNodeWithText(LONG_TITLE).getUnclippedBoundsInRoot()
        assertTrue(title.bottom - title.top > 24.dp)
        assertEquals(top.value, title.top.value, 1f)
    }

    @Test
    fun pageThatDoesNotScroll_showsNoTitle() {
        show("VStack")

        compose.onNodeWithText("Run").assertIsDisplayed()
        compose.onNodeWithText("Workouts").assertDoesNotExist()
    }

    @Test
    fun emptyList_showsItsTitle() {
        val page = show("List")

        compose.runOnIdle { page.children.single().children.clear() }

        compose.onNodeWithText("Workouts").assertIsDisplayed()
    }

    private fun isAHeadingAbove(container: String) {
        show(container)

        val title = compose.onNodeWithText("Workouts").assertIsDisplayed()
        title.assert(SemanticsMatcher.keyIsDefined(SemanticsProperties.Heading))
        assertTrue(title.getUnclippedBoundsInRoot().bottom <= compose.onNodeWithText("Run").getUnclippedBoundsInRoot().top)
    }

    private fun show(container: String): UiNode {
        val rows = listOf("Run", "Yoga", "Swim", "Row").mapIndexed { index, text ->
            UiNode(4 + index, "Button").also { it.attributes["Text"] = text }
        }
        val content = UiNode(3, container).also { it.children += rows }
        val page = UiNode(2, "Page").also {
            it.attributes["Title"] = "Workouts"
            it.children += content
        }
        val root = UiNode(0, "#root").also { it.children += UiNode(1, "NavigationStack").also { stack -> stack.children += page } }
        compose.setContent {
            WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
        }
        return page
    }

    private companion object {
        const val LONG_TITLE = "Workouts of this week and of the one before it"
    }
}
