package com.kebechet.watchious.host

import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.junit4.createComposeRule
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
            }
        }

        val unread = sent - read - NOT_FOR_THIS_HOST
        assertEquals("These attributes of these controls are never read", emptyList<String>(), unread.filterNot { it.startsWith("Apple.") })
    }

    private fun UiNode.addAttributesTo(names: MutableSet<String>) {
        attributes.keys.forEach { names += "$type.$it" }
        children.forEach { it.addAttributesTo(names) }
    }

    private companion object {
        // The C# side's own, and what only watchOS has.
        val NOT_FOR_THIS_HOST = setOf(
            "Page.Route", "Image.AppleSymbol", "Button.AppleSymbol", "IconButton.AppleSymbol", "ToolbarItem.AppleSymbol", "Card.AppleSymbol",
            "NavigationStack.DismissText", "NavigationStack.BackText", "NavigationStack.CancelledBackCount", "Page.IsModal",
        )
    }
}
