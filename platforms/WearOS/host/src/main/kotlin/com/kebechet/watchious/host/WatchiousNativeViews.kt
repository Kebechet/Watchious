package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color

// The composables of an app, or of a package, that its pages show with a NativeView of C#. A library registers them when the app
// starts, in an Initializer of androidx.startup, under the names that its SwiftUI views have in the watchOS host.
object WatchiousNativeViews {
    private val views = mutableMapOf<String, @Composable (WatchiousNativeView) -> Unit>()

    fun register(name: String, content: @Composable (WatchiousNativeView) -> Unit) {
        require(name !in views) { "There is already a native view with the name $name." }
        views[name] = content
    }

    internal operator fun get(name: String): (@Composable (WatchiousNativeView) -> Unit)? = views[name]
}

// What C# sent for a NativeView. A composable that reads something here is composed again when it changes.
class WatchiousNativeView internal constructor(private val node: UiNode, private val dispatch: EventDispatch) {
    // False also when a control around it is disabled.
    val isEnabled: Boolean
        @Composable @ReadOnlyComposable get() = LocalIsEnabled.current

    // On the dimmed always-on screen, which should be mostly black and not move.
    val isAmbient: Boolean
        @Composable @ReadOnlyComposable get() = LocalIsAmbient.current

    fun attribute(name: String): String? = node.attribute(PREFIX + name)

    // A Color of C#, which can be one of the theme's, and is darker on the dimmed screen.
    @Composable
    @ReadOnlyComposable
    fun color(name: String): Color? = attribute(name)?.let { parseContentColor(it) }

    // Runs the C# handler of the event, if there is one.
    fun dispatch(event: String, value: String? = null) = node.dispatch(PREFIX + event, value, dispatch)

    private companion object {
        // C# adds it too (NativeViewAttributes), so that a name never means one of a control's own attributes.
        const val PREFIX = "Native."
    }
}

@Composable
internal fun NativeView(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val name = node.attribute("ViewName") ?: return
    val content = WatchiousNativeViews[name]
    if (content == null) {
        UnknownNode(node, name, dispatch, modifier)
        return
    }

    val view = remember(node, dispatch) { WatchiousNativeView(node, dispatch) }
    Box(modifier, propagateMinConstraints = true) { content(view) }
}
