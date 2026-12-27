package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.wear.compose.material3.AlertDialog
import androidx.wear.compose.material3.AlertDialogDefaults
import androidx.wear.compose.material3.MaterialTheme

// Something no error boundary in the app caught. The details are the exception, which only a debug build gives.
internal class HostError(val details: String?)

@Composable
internal fun ErrorDialog(error: HostError?, title: String?, onDismiss: () -> Unit) {
    // The dialog still shows the error while it slides away.
    var shown by remember { mutableStateOf(error) }
    if (error != null) {
        shown = error
    }
    val details = shown?.details
    AlertDialog(
        visible = error != null,
        onDismissRequest = onDismiss,
        modifier = Modifier.passesExtraButtonsOn(),
        title = { WatchText(title ?: "Something went wrong", textAlign = TextAlign.Center) },
        text = if (details == null) null else ({ WatchText(details, style = MaterialTheme.typography.bodyExtraSmall) }),
        edgeButton = { AlertDialogDefaults.EdgeButton(onClick = onDismiss) },
    )
}
