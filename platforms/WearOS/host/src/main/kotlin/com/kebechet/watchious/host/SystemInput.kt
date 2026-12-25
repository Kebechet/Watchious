package com.kebechet.watchious.host

import android.app.Activity
import android.app.RemoteInput
import android.content.ActivityNotFoundException
import android.content.Intent
import android.util.Log
import android.view.inputmethod.EditorInfo
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.wear.input.RemoteInputIntentHelper
import androidx.wear.input.wearableExtender

// The system's full-screen input, where the user picks between voice, keyboard, handwriting and emoji. It is an activity of its own,
// whose result WatchiousActivity.OnActivityResult passes on. An activity that Android has created anew behind it doesn't know who asked, so
// the text is lost then.
internal class SystemInput(private val activity: Activity) {
    private var onText: ((String) -> Unit)? = null

    // False on a watch that has none.
    fun open(label: String, onText: (String) -> Unit): Boolean {
        val input = RemoteInput.Builder(TEXT_KEY)
            .setLabel(label)
            .wearableExtender { setInputActionType(EditorInfo.IME_ACTION_DONE) }
            .build()
        val intent = RemoteInputIntentHelper.putRemoteInputsExtra(RemoteInputIntentHelper.createActionRemoteInputIntent(), listOf(input))
        try {
            activity.startActivityForResult(intent, REQUEST_CODE)
        } catch (exception: ActivityNotFoundException) {
            Log.w(LOG_TAG, "This watch has no full-screen text input, so the field opens the keyboard.", exception)
            return false
        }
        this.onText = onText
        return true
    }

    // Whether the result was for this one.
    fun onActivityResult(requestCode: Int, data: Intent?): Boolean {
        if (requestCode != REQUEST_CODE) {
            return false
        }
        val answer = onText
        onText = null
        // Without a text the user went back.
        RemoteInput.getResultsFromIntent(data ?: return true)?.getCharSequence(TEXT_KEY)?.let { answer?.invoke(it.toString()) }
        return true
    }

    private companion object {
        const val TEXT_KEY = "watchious_text"

        // Right below the ones of WearOSPermissions.
        const val REQUEST_CODE = 0x72FF
    }
}

internal val LocalSystemInput = staticCompositionLocalOf<SystemInput?> { null }
