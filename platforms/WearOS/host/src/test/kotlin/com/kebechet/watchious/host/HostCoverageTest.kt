package com.kebechet.watchious.host

import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipe
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// The golden files have every attribute of every control (HostCoverageTests in C# checks it), and a host that draws them has to
// read each one.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class HostCoverageTest {
    @get:Rule
    val compose = createComposeRule()

    @After
    fun stopRecording() {
        UiNode.onAttributeRead = null
    }

    @OptIn(ExperimentalTestApi::class)
    @Test
    fun everyAttributeOfEveryControlIsRead() {
        registerMeter()
        val sent = sortedSetOf<String>()
        val read = mutableSetOf<String>()
        UiNode.onAttributeRead = { type, name -> read += "$type.$name" }
        var tree by mutableStateOf(UiTree())
        compose.setContent {
            key(tree) { WatchiousScreen(tree.root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
        }

        Golden.names.forEach { name ->
            val next = UiTree()
            tree = next
            Golden.read(name).filterNot { it.isRefused }.forEach { batch ->
                compose.runOnIdle { next.apply(batch.patches) }
                compose.waitForIdle()
                next.root.addAttributesTo(sent)
                if (name == "swipe-actions") {
                    // Their icons and colors are only drawn once a swipe shows them.
                    listOf("Milk", "Coffee").forEach(::pullToTheSide)
                }
                if (name == "digitalcrownrotation") {
                    // How the crown turns it.
                    compose.onRoot().performRotaryScrollInput { rotateToScrollVertically(400f) }
                    compose.waitForIdle()
                }
                if (name == "date-pickers") {
                    // Its limits are for the screen that it opens.
                    compose.onAllNodesWithText("Race day").onFirst().performClick()
                    compose.waitForIdle()
                }
            }
        }

        val unread = sent - read - NOT_FOR_THIS_HOST
        assertEquals("These attributes of these controls are never read", emptyList<String>(), unread.filterNot { it.startsWith("Apple.") })
    }

    private fun pullToTheSide(row: String) {
        if (compose.onAllNodesWithText(row).fetchSemanticsNodes().isNotEmpty()) {
            compose.onNodeWithText(row).performTouchInput { swipe(Offset(right - 20f, centerY), Offset(right - 120f, centerY), durationMillis = 600) }
            compose.waitForIdle()
        }
    }

    private fun UiNode.addAttributesTo(names: MutableSet<String>) {
        attributes.keys.forEach { names += "$type.$it" }
        children.forEach { it.addAttributesTo(names) }
    }

    private companion object {
        // The C# side's own, and what only watchOS has.
        val NOT_FOR_THIS_HOST = setOf(
            "Page.Route", "Image.AppleSymbol", "Button.AppleSymbol", "IconButton.AppleSymbol", "ToolbarItem.AppleSymbol", "Card.AppleSymbol", "SwipeItem.AppleSymbol",
            "NavigationStack.DismissText", "NavigationStack.BackText", "NavigationStack.CancelledBackCount", "Page.IsModal",
            "Notification.Id", "Notification.IsInteractive",
        )
    }
}
