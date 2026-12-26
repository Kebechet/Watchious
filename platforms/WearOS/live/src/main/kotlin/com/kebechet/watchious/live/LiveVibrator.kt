package com.kebechet.watchious.live

import android.content.Context
import android.os.Build
import android.os.VibrationEffect
import android.os.Vibrator
import android.os.VibratorManager
import org.json.JSONArray
import org.json.JSONObject

// IHaptics and IVibration. The computer sends the vibration of each HapticFeedback (HapticPattern.cs).
internal class LiveVibrator(context: Context) {
    private val vibrator: Vibrator = if (Build.VERSION.SDK_INT >= 31) {
        context.getSystemService(VibratorManager::class.java).defaultVibrator
    } else {
        context.getSystemService(Vibrator::class.java)
    }

    fun play(pattern: JSONObject) {
        val steps = pattern.getJSONArray("steps").items { getJSONObject(it) }
        val primitives = steps.map { it.getInt("primitive") }
        val effect = if (vibrator.areAllPrimitivesSupported(*primitives.distinct().toIntArray())) {
            val composition = VibrationEffect.startComposition()
            steps.forEach { composition.addPrimitive(it.getInt("primitive"), 1f, it.getInt("delay")) }
            composition.compose()
        } else {
            VibrationEffect.createWaveform(pattern.getJSONArray("rhythm").items { getLong(it) }.toLongArray(), -1)
        }
        vibrator.vibrate(effect)
    }

    fun vibrate(milliseconds: Long) {
        vibrator.vibrate(VibrationEffect.createOneShot(milliseconds, VibrationEffect.DEFAULT_AMPLITUDE))
    }

    fun stop() {
        vibrator.cancel()
    }

    private fun <T> JSONArray.items(read: JSONArray.(Int) -> T): List<T> = (0 until length()).map { read(it) }
}
