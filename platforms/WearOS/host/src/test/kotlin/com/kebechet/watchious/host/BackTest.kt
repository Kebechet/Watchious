package com.kebechet.watchious.host

import android.app.Activity
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.TouchInjectionScope
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import androidx.compose.ui.test.swipeRight
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// The user's ways back (https://github.com/Kebechet/Watchious/issues/120).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class BackTest {
    @get:Rule
    val compose = createComposeRule()

    private val backNavigation = BackNavigation(Robolectric.buildActivity(Activity::class.java).get())
    private val sent = mutableListOf<String>()

    @Test
    fun openedPage_goesBack() {
        show(root(), page())

        compose.onRoot().performTouchInput { swipeRight() }
        assertSent("back 1")

        assertTrue(backNavigation.handleBack())
        assertSent("back 1", "back 1")
    }

    @Test
    fun pageThatHandlesBack_isAskedAndStays() {
        show(root(), page().also { it.events["backpressed"] = BACK_PRESSED })

        compose.onRoot().performTouchInput { swipeRight() }
        compose.onNodeWithText("Page").assertIsDisplayed()
        assertSent("backpressed null")

        assertTrue(backNavigation.handleBack())
        assertSent("backpressed null", "backpressed null")
    }

    @Test
    fun shortSwipe_asksNothing() {
        show(root(), page().also { it.events["backpressed"] = BACK_PRESSED })

        compose.onRoot().performTouchInput { swipe(centerLeft, centerLeft.copy(x = width * 0.3f), durationMillis = 2_000) }

        assertSent()
    }

    @Test
    fun pageWithBackTurnedOff_staysWithoutAskingOrPressingItsButton() {
        show(root(), page().also {
            it.attributes["IsBackEnabled"] = "false"
            it.events["backpressed"] = BACK_PRESSED
        })

        compose.onRoot().performTouchInput { swipeRight() }
        compose.onNodeWithText("End").performTouchInput { swipeInside() }

        assertTrue(backNavigation.handleBack())
        assertSent()
    }

    @Test
    fun backTurnedOnAgain_goesBack() {
        val page = page().also { it.attributes["IsBackEnabled"] = "false" }
        show(root(), page)
        compose.onRoot().performTouchInput { swipeRight() }

        compose.runOnIdle { page.attributes.remove("IsBackEnabled") }
        compose.onRoot().performTouchInput { swipeRight() }

        assertSent("back 1")
    }

    @Test
    fun rootPage_leavesTheAppUnlessBackIsTurnedOff() {
        val page = page()
        show(page)

        compose.runOnIdle { assertFalse(backNavigation.handleBack()) }

        compose.runOnIdle { page.attributes["IsBackEnabled"] = "false" }

        compose.runOnIdle { assertTrue(backNavigation.handleBack()) }
        assertSent()
    }

    private fun assertSent(vararg events: String) = compose.runOnIdle { assertEquals(events.toList(), sent) }

    private fun TouchInjectionScope.swipeInside() = swipe(centerLeft.copy(x = width * 0.1f), centerRight.copy(x = width * 0.9f))

    private fun show(vararg pages: UiNode) {
        val root = node("#root", node("NavigationStack", *pages).also { it.events["back"] = BACK })
        compose.setContent {
            CompositionLocalProvider(LocalBackNavigation provides backNavigation) {
                WatchiousScreen(
                    root,
                    error = null,
                    onDismissError = {},
                    dispatch = { handler, _, value -> sent += "${EVENT_NAMES[handler]} $value" },
                )
            }
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").also {
        it.attributes["Text"] = text
        it.events["click"] = CLICK
    }

    private fun root() = node("Page", label("Root"))

    private fun page() = node("Page", node("VStack", label("Page"), button("End")))

    private companion object {
        const val BACK = 1L
        const val BACK_PRESSED = 2L
        const val CLICK = 3L
        val EVENT_NAMES = mapOf(BACK to "back", BACK_PRESSED to "backpressed", CLICK to "click")
    }
}
