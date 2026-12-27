package com.kebechet.watchious.host

import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.CurvedTextStyle
import androidx.wear.compose.material3.ConfirmationDialog
import androidx.wear.compose.material3.ConfirmationDialogDefaults
import androidx.wear.compose.material3.CurvedTextDefaults
import androidx.wear.compose.material3.FailureConfirmationDialog
import androidx.wear.compose.material3.OpenOnPhoneDialog
import androidx.wear.compose.material3.OpenOnPhoneDialogDefaults
import androidx.wear.compose.material3.SuccessConfirmationDialog
import androidx.wear.compose.material3.confirmationDialogCurvedText
import androidx.wear.compose.material3.openOnPhoneDialogCurvedText

// A dialog that closes by itself (IDialogService.DisplayConfirmationAsync in C#), as Material's own: with a short text along the
// screen's edge. Material cuts a longer one off there, so that shows in lines under a smaller icon.
@Composable
internal fun Confirmation(node: UiNode, isOpen: Boolean, dismiss: () -> Unit) {
    val text = node.attribute("Title").orEmpty()
    val kind = node.attribute("Kind")
    val duration = node.attribute("Duration")?.toLongOrNull() ?: ConfirmationDialogDefaults.DurationMillis
    val style = ConfirmationDialogDefaults.curvedTextStyle
    val maxSweepAngle = if (kind == "OpenOnPhone") OPEN_ON_PHONE_MAX_SWEEP_ANGLE else CurvedTextDefaults.StaticContentMaxSweepAngle
    if (!fitsAlongTheEdge(text, style, maxSweepAngle)) {
        ConfirmationInLines(text, kind, isOpen, duration, dismiss)
        return
    }

    when (kind) {
        "Failure" -> FailureConfirmationDialog(
            visible = isOpen,
            onDismissRequest = dismiss,
            modifier = Modifier.passesExtraButtonsOn(),
            curvedText = { confirmationDialogCurvedText(text, style) },
            durationMillis = duration,
            // Material's default is a lost connection to the phone.
            content = { ConfirmationDialogDefaults.GenericFailureIcon() },
        )
        "OpenOnPhone" -> OpenOnPhoneDialog(
            visible = isOpen,
            onDismissRequest = dismiss,
            modifier = Modifier.passesExtraButtonsOn(),
            curvedText = { openOnPhoneDialogCurvedText(text, style) },
            durationMillis = duration,
        )
        else -> {
            if (kind != "Success") {
                reportUnknownValue(kind, "Kind", node.type)
            }
            SuccessConfirmationDialog(
                visible = isOpen,
                onDismissRequest = dismiss,
                modifier = Modifier.passesExtraButtonsOn(),
                curvedText = { confirmationDialogCurvedText(text, style) },
                durationMillis = duration,
            )
        }
    }
}

@Composable
private fun ConfirmationInLines(text: String, kind: String?, isOpen: Boolean, duration: Long, dismiss: () -> Unit) {
    // Material plays it only with the text along the edge.
    val haptics = LocalHapticFeedback.current
    LaunchedEffect(isOpen) {
        if (isOpen && kind != "OpenOnPhone") {
            haptics.performHapticFeedback(if (kind == "Failure") HapticFeedbackType.Reject else HapticFeedbackType.Confirm)
        }
    }

    val iconSize = Modifier.size(ConfirmationDialogDefaults.SmallIconSize)
    ConfirmationDialog(
        visible = isOpen,
        onDismissRequest = dismiss,
        modifier = Modifier.passesExtraButtonsOn(),
        text = { WatchText(text) },
        colors = if (kind == "Failure") ConfirmationDialogDefaults.failureColors() else ConfirmationDialogDefaults.colors(),
        durationMillis = duration,
    ) {
        when (kind) {
            "Failure" -> ConfirmationDialogDefaults.GenericFailureIcon(iconSize)
            "OpenOnPhone" -> OpenOnPhoneDialogDefaults.Icon(iconSize)
            else -> ConfirmationDialogDefaults.SuccessIcon(iconSize)
        }
    }
}

@Composable
private fun fitsAlongTheEdge(text: String, style: CurvedTextStyle, maxSweepAngle: Float): Boolean {
    val configuration = LocalConfiguration.current
    if (!configuration.isScreenRound) {
        return false
    }
    val straightStyle = TextStyle(
        fontSize = style.fontSize,
        fontFamily = style.fontFamily,
        fontWeight = style.fontWeight,
        letterSpacing = style.letterSpacingCounterClockwise,
    )
    val width = rememberTextMeasurer().measure(text, straightStyle, softWrap = false).size.width
    val radius = configuration.screenWidthDp.dp / 2 - EDGE_TEXT_DEPTH
    val arc = Math.toRadians(maxSweepAngle.toDouble()) * radius.value
    return with(LocalDensity.current) { width.toDp() }.value <= arc
}

// From the screen's edge to the middle of the text along it.
private val EDGE_TEXT_DEPTH = 14.dp

// In openOnPhoneDialogCurvedText, which doesn't tell it.
private const val OPEN_ON_PHONE_MAX_SWEEP_ANGLE = 200f
