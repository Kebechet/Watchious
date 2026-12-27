package com.kebechet.watchious.live

import android.content.Context
import android.view.KeyEvent
import androidx.wear.input.WearableButtons
import org.json.JSONArray
import org.json.JSONObject

// The watch's extra buttons, as WearOSHardwareButtons.cs reads them, each by its number in C#'s HardwareButton. No emulator has any,
// though they press them when adb says so.
internal class LiveHardwareButtons(private val context: Context) {
    private val buttons = KEYS.filter { WearableButtons.getButtonInfo(context, it) != null }

    val count: Int get() = buttons.size

    fun describe(): JSONArray {
        val density = context.resources.displayMetrics.density
        return JSONArray(buttons.map { key ->
            val button = JSONObject().put("button", KEYS.indexOf(key))
            val info = WearableButtons.getButtonInfo(context, key)
            if (info != null && info.locationZone != WearableButtons.LOCATION_UNKNOWN) {
                button.put("label", WearableButtons.getButtonLabel(context, key)).put("x", info.x / density).put("y", info.y / density)
            }
            button
        })
    }

    companion object {
        const val FEATURE = "HardwareButtons"

        private val KEYS = listOf(KeyEvent.KEYCODE_STEM_1, KeyEvent.KEYCODE_STEM_2, KeyEvent.KEYCODE_STEM_3)

        // By the name in C#. Null for another key.
        fun nameOf(key: Int): String? = if (key in KEYS) "Stem${KEYS.indexOf(key) + 1}" else null
    }
}
