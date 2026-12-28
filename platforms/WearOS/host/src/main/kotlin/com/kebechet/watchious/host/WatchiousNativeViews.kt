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

// What C# sent for a NativeView or a NativePart. A composable that reads something here is composed again when it changes.
sealed class WatchiousNativeNode(internal val node: UiNode, internal val dispatch: EventDispatch) {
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

class WatchiousNativeView internal constructor(
    node: UiNode,
    dispatch: EventDispatch,
    // Whether it has the whole screen (NativeView.FillsScreen in C#), so on a round one its corners aren't seen, and the time is over it.
    val isFullScreen: Boolean,
) : WatchiousNativeNode(node, dispatch) {
    // False also when a control around it is disabled.
    val isEnabled: Boolean
        @Composable @ReadOnlyComposable get() = LocalIsEnabled.current

    // On the dimmed always-on screen, which should be mostly black and not move.
    val isAmbient: Boolean
        @Composable @ReadOnlyComposable get() = LocalIsAmbient.current

    // In the order that they have in C#.
    val parts: List<WatchiousNativePart>
        get() = node.children.filter { it.type == "NativePart" }.map { WatchiousNativePart(it, dispatch) }

    // For a view that the crown or the rotating bezel turns. As with Watchious's own controls, a touch gives it the crown, and it has it from
    // the start on a page where nothing else wants it. onTurn gets the pixels that a list would scroll, positive ones towards its end.
    @Composable
    fun crown(onTurn: (Float) -> Unit): Modifier = Modifier.controlCrown(node, dispatch) { onTurn(it.verticalScrollPixels) }
}

// Such as a pin of a map.
class WatchiousNativePart internal constructor(node: UiNode, dispatch: EventDispatch) : WatchiousNativeNode(node, dispatch) {
    val name: String = node.attribute("PartName").orEmpty()

    // Stays the same as long as C# has the part, also when others come and go: for key().
    val id: Int = node.id

    override fun equals(other: Any?): Boolean = other is WatchiousNativePart && other.node === node && other.dispatch === dispatch

    override fun hashCode(): Int = id
}

// The NativeView that is all there is on a page or a tab, and wants the whole screen.
internal fun UiNode.fullScreenView(): UiNode? = children.filterNot { it.takesNoPlace() }.singleOrNull()
    ?.takeIf { it.type == "NativeView" && it.attribute("FillsScreen") == "true" }

@Composable
internal fun NativeView(node: UiNode, dispatch: EventDispatch, modifier: Modifier, isFullScreen: Boolean) {
    val name = node.attribute("ViewName") ?: return
    val content = WatchiousNativeViews[name]
    if (content == null) {
        UnknownNode(node, name, dispatch, modifier)
        return
    }

    val view = remember(node, dispatch, isFullScreen) { WatchiousNativeView(node, dispatch, isFullScreen) }
    Box(modifier, propagateMinConstraints = true) { content(view) }
}
