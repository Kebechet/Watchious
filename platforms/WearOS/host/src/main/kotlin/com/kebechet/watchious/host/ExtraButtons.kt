package com.kebechet.watchious.host

import android.app.Activity
import android.view.KeyEvent
import android.view.View
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.node.ModifierNodeElement
import androidx.compose.ui.node.requireView
import androidx.compose.ui.platform.InspectorInfo
import androidx.compose.ui.platform.LocalContext

// For a dialog, whose window gets the keys while it's open. The watch's extra buttons are the activity's (IHardwareButtons in C#), as an
// app counts a lap, say, also while it still shows that the last one is saved.
@Composable
internal fun Modifier.passesExtraButtonsOn(): Modifier = then(PassExtraButtonsOnElement(LocalContext.current as? Activity))

private data class PassExtraButtonsOnElement(private val activity: Activity?) : ModifierNodeElement<PassExtraButtonsOnNode>() {
    override fun create() = PassExtraButtonsOnNode(activity)

    override fun update(node: PassExtraButtonsOnNode) {
        node.activity = activity
    }

    override fun InspectorInfo.inspectableProperties() {
        name = "passesExtraButtonsOn"
    }
}

private class PassExtraButtonsOnNode(var activity: Activity?) : Modifier.Node() {
    private var view: View? = null
    private val listener = View.OnUnhandledKeyEventListener { _, event ->
        event.keyCode in KeyEvent.KEYCODE_STEM_1..KeyEvent.KEYCODE_STEM_3 && activity?.dispatchKeyEvent(event) == true
    }

    override fun onAttach() {
        view = requireView().also { it.addOnUnhandledKeyEventListener(listener) }
    }

    override fun onDetach() {
        view?.removeOnUnhandledKeyEventListener(listener)
        view = null
    }
}
