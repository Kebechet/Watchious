package com.kebechet.watchious.host

import android.content.Context
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.TouchInjectionScope
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import androidx.compose.ui.test.swipeLeft
import androidx.test.core.app.ApplicationProvider
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class TabViewTest {
    @get:Rule
    val compose = createComposeRule()

    private val sent = mutableListOf<String>()

    @Test
    fun crown_turnsTabsAboveEachOther() {
        show(tabView("VerticalPage", tab(label("Metrics")), tab(label("Controls")), tab(label("Music"))))

        turnCrown(TURN)

        compose.onNodeWithText("Controls").assertIsDisplayed()
        compose.onNodeWithText("Metrics").assertIsNotDisplayed()
        assertSent("selected 1")

        turnCrown(-TURN)

        compose.onNodeWithText("Metrics").assertIsDisplayed()
        assertSent("selected 1", "selected 0")
    }

    @Test
    fun crown_leavesTabsSideBySide() {
        show(tabView("HorizontalPage", tab(label("Metrics")), tab(label("Controls"))))

        turnCrown(TURN)

        compose.onNodeWithText("Metrics").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun crown_scrollsTheListOfATabToItsEnd_andThenTurnsTheTabs() {
        show(tabView("VerticalPage", tab(longList("Lap")), tab(longList("Song"))))

        turnCrown(TURN)

        compose.onNodeWithText("Lap 1").assertIsNotDisplayed()
        assertSent()

        turnCrown(10 * TURN)

        compose.onNodeWithText("Lap 20").assertIsDisplayed()
        assertSent()

        turnCrown(TURN)

        // The rest of the turn leaves the new tab's list where it was.
        compose.onNodeWithText("Song 1").assertIsDisplayed()
        assertSent("selected 1")

        turnCrown(TURN)

        compose.onNodeWithText("Song 1").assertIsNotDisplayed()
        assertSent("selected 1")
    }

    @Test
    fun crown_quickTurn_doesNotPassATabWithAList() {
        show(tabView("VerticalPage", tab(label("Metrics")), tab(longList("Lap")), tab(label("Controls"))))

        turnCrown(4 * TURN)

        compose.onNodeWithText("Lap 1").assertIsDisplayed()
        assertSent("selected 1")
    }

    // As that of a Galaxy Watch.
    @Test
    fun bezel_quickSteps_doNotPassATabWithAList() {
        val context = ApplicationProvider.getApplicationContext<Context>()
        shadowOf(context.packageManager).setSystemFeature("android.hardware.rotaryencoder.lowres", true)
        show(tabView("VerticalPage", tab(label("Metrics")), tab(label("Splits")), tab(longList("Lap")), tab(label("Controls"))))

        turnCrown(128f, steps = 1)

        compose.onNodeWithText("Splits").assertIsDisplayed()
        assertSent("selected 1")

        turnCrown(4 * 128f, steps = 4)

        compose.onNodeWithText("Lap 1").assertIsDisplayed()
        assertSent("selected 1", "selected 2")

        turnCrown(100 * 128f, steps = 100)
        turnCrown(128f, steps = 1)

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent("selected 1", "selected 2", "selected 3")
    }

    @Test
    fun crown_atTheEndOfAList_scrollsItBack() {
        show(tabView("VerticalPage", tab(longList("Lap"))))
        turnCrown(10 * TURN)
        // Past the list, where there is no tab.
        turnCrown(TURN)

        turnCrown(-10 * TURN)

        compose.onNodeWithText("Lap 1").assertIsDisplayed()
    }

    @Test
    fun crown_turnsTheTouchedPickerOfATab_andTheTabsAgainAfterATouchBesideIt() {
        val picker = node("Picker").also {
            it.attributes["Items"] = "One\nTwo\nThree\nFour\nFive\nSix\nSeven\nEight"
            it.attributes["SelectedIndex"] = "0"
            it.events["selected"] = PICKED
        }
        show(tabView("VerticalPage", tab(label("Above"), picker), tab(label("Controls"))))
        compose.onRoot().performTouchInput {
            down(center)
            up()
        }

        turnCrown(TURN)

        compose.onNodeWithText("Above").assertIsDisplayed()
        compose.runOnIdle { assertEquals(listOf("picked"), sent.map { it.substringBefore(' ') }) }

        sent.clear()
        compose.onNodeWithText("Above").performTouchInput {
            down(center)
            up()
        }
        turnCrown(TURN)

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent("selected 1")
    }

    @Test
    fun swipe_turnsTabsSideBySide() {
        show(tabView("HorizontalPage", tab(label("Metrics")), tab(label("Controls"))))

        compose.onRoot().performTouchInput { swipeLeft() }

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent("selected 1")
    }

    @Test
    fun slowSwipe_onAnOpenedPage_turnsTheTabs() {
        show(tabView("HorizontalPage", tab(label("Metrics")), tab(label("Controls"))), isOpened = true)

        compose.onRoot().performTouchInput { swipeLeft(durationMillis = 1_500) }

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent("selected 1")

        compose.onRoot().performTouchInput { swipe(center, centerRight, durationMillis = 1_500) }

        compose.onNodeWithText("Metrics").assertIsDisplayed()
        assertSent("selected 1", "selected 0")
    }

    @Test
    fun swipeFromTheEdge_goesBackOnlyOnTheFirstTab() {
        show(tabView("HorizontalPage", tab(label("Metrics")), tab(label("Controls"))), isOpened = true)
        compose.onRoot().performTouchInput { swipeLeft() }

        compose.onRoot().performTouchInput { swipeRightFromTheEdge() }

        compose.onNodeWithText("Metrics").assertIsDisplayed()
        assertSent("selected 1", "selected 0")

        compose.onRoot().performTouchInput { swipeRightFromTheEdge() }

        assertSent("selected 1", "selected 0", "back 1")
    }

    @Test
    fun selectedIndex_turnsToTheTab_withoutAnEvent() {
        val tabView = tabView("VerticalPage", tab(label("Metrics")), tab(label("Controls")), tab(label("Music")))
        tabView.attributes["SelectedIndex"] = "1"
        show(tabView)
        compose.onNodeWithText("Controls").assertIsDisplayed()

        compose.runOnIdle { tabView.attributes["SelectedIndex"] = "2" }

        compose.onNodeWithText("Music").assertIsDisplayed()

        compose.runOnIdle { tabView.attributes["SelectedIndex"] = "0" }

        compose.onNodeWithText("Metrics").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun selectedIndex_thatNoTabHas_showsTheNearestOne() {
        val tabView = tabView("HorizontalPage", tab(label("Metrics")), tab(label("Controls")))
        tabView.attributes["SelectedIndex"] = "7"
        show(tabView)

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun tab_thatComesWithItsIndex_isShown() {
        val tabView = tabView("HorizontalPage", tab(label("Metrics")))
        show(tabView)

        compose.runOnIdle {
            tabView.children += tab(label("Controls"))
            tabView.attributes["SelectedIndex"] = "1"
        }

        compose.onNodeWithText("Controls").assertIsDisplayed()
        assertSent()
    }

    @Test
    fun tab_showsTheToolbarOfItsPage_afterItsOwn() {
        val tabs = tabView("VerticalPage", tab(label("Metrics"), item("Pause")), tab(label("Controls")))
        show(tabs, item("Lock"))

        // The tab's own is its edge button, so the page's is at the bottom of the content.
        compose.onNodeWithText("Pause").assertIsDisplayed()
        compose.onNodeWithText("Lock").assertIsDisplayed()

        turnCrown(TURN)

        compose.onNodeWithText("Pause").assertIsNotDisplayed()
        compose.onNodeWithText("Lock").assertIsDisplayed()
    }

    @Test
    fun tab_showsItsOwnTitle_orElseThatOfItsPage() {
        val laps = tab(longList("Lap"))
        laps.attributes["Title"] = "Laps"
        show(tabView("VerticalPage", laps, tab(longList("Song"))), title = "Run")

        compose.onNodeWithText("Laps").assertIsDisplayed()
        compose.onNodeWithText("Run").assertDoesNotExist()

        turnCrown(10 * TURN)
        turnCrown(TURN)

        compose.onNodeWithText("Run").assertIsDisplayed()
    }

    // In steps as small as a real crown's, and then at rest.
    @OptIn(ExperimentalTestApi::class)
    private fun turnCrown(pixels: Float, steps: Int = 10) {
        compose.onRoot().performRotaryScrollInput {
            repeat(steps) {
                rotateToScrollVertically(pixels / steps)
                advanceEventTime(16)
            }
            advanceEventTime(1_000)
        }
        compose.waitForIdle()
    }

    private fun TouchInjectionScope.swipeRightFromTheEdge() = swipe(centerLeft.copy(x = width * 0.03f), centerRight, durationMillis = 100)

    private fun assertSent(vararg events: String) = compose.runOnIdle { assertEquals(events.toList(), sent) }

    private fun show(vararg content: UiNode, title: String? = null, isOpened: Boolean = false) {
        val page = node("Page", *content)
        title?.let { page.attributes["Title"] = it }
        val pages = if (isOpened) arrayOf(node("Page", label("Below")), page) else arrayOf(page)
        val root = node("#root", node("NavigationStack", *pages).also { it.events["back"] = BACK })
        compose.setContent {
            WatchiousScreen(
                root,
                error = null,
                onDismissError = {},
                dispatch = { handler, _, value -> sent += "${EVENT_NAMES[handler]} $value" },
            )
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun longList(name: String) = node("List", *Array(20) { label("$name ${it + 1}") })

    private fun tab(vararg children: UiNode) = node("Tab", *children)

    private fun tabView(style: String, vararg tabs: UiNode) = node("TabView", *tabs).also {
        it.attributes["Style"] = style
        it.attributes["SelectedIndex"] = "0"
        it.events["selected"] = SELECTED
    }

    private fun item(text: String) = node("ToolbarItem").also { it.attributes["Text"] = text }

    private companion object {
        const val SELECTED = 1L
        const val PICKED = 2L
        const val BACK = 3L
        val EVENT_NAMES = mapOf(SELECTED to "selected", PICKED to "picked", BACK to "back")

        const val TURN = 500f
    }
}
