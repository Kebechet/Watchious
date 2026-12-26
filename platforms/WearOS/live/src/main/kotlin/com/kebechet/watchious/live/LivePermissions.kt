package com.kebechet.watchious.live

import android.Manifest
import android.app.Activity
import android.app.NotificationManager
import android.content.Context
import android.content.pm.PackageManager
import android.location.LocationManager
import android.os.Build
import org.json.JSONObject

// Asks the user for Android's permissions. LivePermissions.cs makes one answer of them, and WearOSPermissions.cs, which does the same in
// an app without live mode, has the reasons. Main thread, but for features.
internal class LivePermissions(private val activity: Activity, private val onAnswered: (Long, Any?) -> Unit) {
    private class Question(val id: Long, val names: List<String>)

    private val refused = activity.getSharedPreferences("watchious_refused_permissions", Context.MODE_PRIVATE)
    private val waiting = ArrayDeque<Question>()
    private var asked: Question? = null
    private var isScreenCovered = false

    // What this live host's manifest declares.
    val features: List<String> by lazy {
        val packageInfo = activity.packageManager.getPackageInfo(activity.packageName, PackageManager.GET_PERMISSIONS)
        packageInfo.requestedPermissions.orEmpty().toList()
    }

    fun check(id: Long, names: List<String>) {
        val states = JSONObject()
        names.forEach {
            states.put(it, JSONObject().put("status", status(it)).put("isAskedAgain", activity.shouldShowRequestPermissionRationale(it)))
        }
        val isLocationOn = activity.getSystemService(LocationManager::class.java).isLocationEnabled
        onAnswered(id, JSONObject().put("isLocationOn", isLocationOn).put("permissions", states))
    }

    // Android answers a question that comes while another one is open at once, as if the user had refused.
    fun request(id: Long, names: List<String>) {
        waiting += Question(id, names)
        askNext()
    }

    fun onResult(requestCode: Int, grantResults: IntArray) {
        val question = asked
        if (requestCode != REQUEST_CODE || question == null) {
            return
        }
        asked = null
        // Without results the question was interrupted.
        if (grantResults.isNotEmpty()) {
            rememberRefused(question.names)
        }
        onAnswered(question.id, null)
        askNext()
    }

    // Android's question is an activity of its own, and stops this one.
    fun onActivityStopped() {
        isScreenCovered = true
    }

    private fun askNext() {
        while (asked == null) {
            val question = waiting.removeFirstOrNull() ?: return
            if (question.names.all { isGranted(it) || !isAsked(it) }) {
                onAnswered(question.id, null)
                continue
            }
            asked = question
            isScreenCovered = false
            activity.requestPermissions(question.names.toTypedArray(), REQUEST_CODE)
        }
    }

    private fun rememberRefused(names: List<String>) {
        val editor = refused.edit()
        names.filter { !isGranted(it) && (!isScreenCovered || activity.shouldShowRequestPermissionRationale(it)) }
            .forEach { editor.putBoolean(it, true) }
        editor.apply()
    }

    private fun status(name: String): String {
        val isRemembered = refused.contains(name)
        if (isGranted(name)) {
            if (isRemembered) {
                refused.edit().remove(name).apply()
            }
            return "Granted"
        }
        if (!isAsked(name)) {
            return "Denied"
        }
        // Android wants an explanation for the background location before the first question too.
        val isExplained = name != Manifest.permission.ACCESS_BACKGROUND_LOCATION && activity.shouldShowRequestPermissionRationale(name)
        return if (isRemembered || isExplained) "Denied" else "Unknown"
    }

    private fun isGranted(name: String) =
        if (isAsked(name)) {
            activity.checkSelfPermission(name) == PackageManager.PERMISSION_GRANTED
        } else {
            activity.getSystemService(NotificationManager::class.java).areNotificationsEnabled()
        }

    // Before Android 13 the notifications need no permission, but the user can turn the app's off.
    private fun isAsked(name: String) = name != "android.permission.POST_NOTIFICATIONS" || Build.VERSION.SDK_INT >= 33

    private companion object {
        const val REQUEST_CODE = 0x7300
    }
}
