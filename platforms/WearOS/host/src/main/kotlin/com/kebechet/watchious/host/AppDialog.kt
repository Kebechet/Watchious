package com.kebechet.watchious.host

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.Close
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.lazy.ScalingLazyListScope
import androidx.wear.compose.foundation.lazy.items
import androidx.wear.compose.material3.AlertDialog
import androidx.wear.compose.material3.AlertDialogDefaults
import androidx.wear.compose.material3.Button
import androidx.wear.compose.material3.ButtonDefaults
import androidx.wear.compose.material3.EdgeButton
import androidx.wear.compose.material3.EdgeButtonSize
import androidx.wear.compose.material3.Icon
import androidx.wear.compose.material3.IconButtonDefaults
import androidx.wear.compose.material3.MaterialTheme

// The dialog the app opened (IDialogService in C#), over the pages of its NavigationStack. C# removes it when it has the answer.
@Composable
internal fun OpenDialog(stack: UiNode, dispatch: EventDispatch) {
    val open = stack.children.firstOrNull { it.type == "Dialog" }
    var shown by remember { mutableStateOf(open) }
    var closing by remember { mutableStateOf<UiNode?>(null) }
    if (open != shown) {
        closing = shown
        shown = open
    }
    // A closed dialog still shows what it asked while it fades out, and the next one is a dialog of its own: Material keeps one that
    // the user swiped away hidden for as long as it's visible.
    listOfNotNull(closing, open).forEach { dialog ->
        key(dialog.id) {
            AppDialog(dialog, isOpen = dialog == open, dispatch)
        }
    }
}

@Composable
private fun AppDialog(node: UiNode, isOpen: Boolean, dispatch: EventDispatch) {
    // Not a tap on a dialog that fades out: it has its answer.
    val dispatchWhileOpen: EventDispatch = { eventHandlerId, eventName, value ->
        if (isOpen) {
            dispatch(eventHandlerId, eventName, value)
        }
    }
    val click = { button: UiNode -> button.dispatch("click", null, dispatchWhileOpen) }
    val dismiss = { node.dispatch("dismissed", null, dispatchWhileOpen) }
    if (node.attribute("Style") == "Confirmation") {
        Confirmation(node, isOpen, dismiss)
        return
    }

    val buttons = node.children.filter { it.type == "Button" }
    val textField = node.children.firstOrNull { it.type == "TextField" }
    val message = node.attribute("Message")
    val title: @Composable () -> Unit = { WatchText(node.attribute("Title").orEmpty(), textAlign = TextAlign.Center) }
    val text: (@Composable () -> Unit)? = if (message.isNullOrEmpty()) null else ({ WatchText(message, textAlign = TextAlign.Center) })
    val content: (ScalingLazyListScope.() -> Unit)? = if (textField == null) {
        null
    } else {
        { item { WatchTextField(textField, dispatchWhileOpen, Modifier.fillMaxWidth()) } }
    }

    val isAmbient = LocalIsAmbient.current
    val cancel = buttons.firstOrNull { it.attribute("Role") == "Cancel" }
    val accept = buttons.firstOrNull { it != cancel }
    if (node.attribute("Style") == "ActionSheet") {
        AlertDialog(
            visible = isOpen,
            onDismissRequest = dismiss,
            modifier = Modifier.passesExtraButtonsOn(),
            title = title,
            text = text,
            content = { items(buttons, key = { it.id }) { ListButton(it, onClick = { click(it) }) } },
        )
    } else if (accept == null || cancel == null) {
        val button = accept ?: cancel ?: return
        AlertDialog(
            visible = isOpen,
            onDismissRequest = dismiss,
            modifier = Modifier.passesExtraButtonsOn(),
            title = title,
            text = text,
            edgeButton = {
                // AlertDialogDefaults.EdgeButton, which takes no border.
                EdgeButton(
                    onClick = { click(button) },
                    buttonSize = EdgeButtonSize.Medium,
                    colors = if (isAmbient) ButtonDefaults.outlinedButtonColors() else ButtonDefaults.buttonColors(),
                    border = ambientBorder(isEnabled = true),
                ) { WatchText(button.attribute("Text").orEmpty()) }
            },
            content = content,
        )
    } else {
        AlertDialog(
            visible = isOpen,
            onDismissRequest = dismiss,
            modifier = Modifier.passesExtraButtonsOn(),
            title = title,
            text = text,
            confirmButton = {
                val colors = MaterialTheme.colorScheme
                AlertDialogDefaults.ConfirmButton(
                    onClick = { click(accept) },
                    colors = if (isAmbient) {
                        IconButtonDefaults.outlinedIconButtonColors(if (accept.isDestructive()) colors.error else Color.Unspecified)
                    } else if (accept.isDestructive()) {
                        IconButtonDefaults.filledIconButtonColors(containerColor = colors.error, contentColor = colors.onError)
                    } else {
                        IconButtonDefaults.filledIconButtonColors()
                    },
                ) {
                    Icon(Icons.Rounded.Check, contentDescription = accept.attribute("Text"), modifier = Modifier.size(DIALOG_ICON_SIZE))
                }
            },
            dismissButton = {
                AlertDialogDefaults.DismissButton(onClick = { click(cancel) }) {
                    Icon(Icons.Rounded.Close, contentDescription = cancel.attribute("Text"), modifier = Modifier.size(DIALOG_ICON_SIZE))
                }
            },
            content = content,
        )
    }
}

@Composable
private fun ListButton(node: UiNode, onClick: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    val isOutlined = node.attribute("Role") == "Cancel" || LocalIsAmbient.current
    Button(
        onClick = onClick,
        modifier = Modifier.fillMaxWidth(),
        colors = when {
            node.isDestructive() && isOutlined -> ButtonDefaults.outlinedButtonColors(colors.error)
            node.isDestructive() -> ButtonDefaults.buttonColors(containerColor = colors.error, contentColor = colors.onError)
            isOutlined -> ButtonDefaults.outlinedButtonColors()
            else -> ButtonDefaults.filledTonalButtonColors()
        },
        border = if (isOutlined) ButtonDefaults.outlinedButtonBorder(enabled = true) else null,
        label = { WatchText(node.attribute("Text").orEmpty(), modifier = Modifier.fillMaxWidth(), textAlign = TextAlign.Center) },
    )
}

private fun UiNode.isDestructive(): Boolean = attribute("Role") == "Destructive"

// As Material's own ✓ and ✕, which don't take another description than "Confirm" and "Dismiss".
private val DIALOG_ICON_SIZE = 28.dp
