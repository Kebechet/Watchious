package com.kebechet.watchious.live

import android.app.Activity
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.database.ContentObserver
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import android.net.Uri
import android.os.BatteryManager
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.PowerManager
import android.provider.Settings
import android.util.Log
import android.view.WindowManager
import android.view.accessibility.AccessibilityEvent
import android.view.accessibility.AccessibilityManager
import androidx.lifecycle.Lifecycle
import com.kebechet.watchious.host.WatchiousComposeHost
import org.json.JSONObject
import kotlin.math.roundToInt

// The watch for the app on the computer: what it says of itself, by the names of Watchious.Preview's PreviewSettings.cs, and what the
// app has it do (LiveWatch.cs there). In an app without live mode Watchious.Hosts.WearOS does this in C#, so what is not obvious here
// is explained there. Main thread, but for describe, settings and call.
internal class LiveWatch(private val activity: Activity, host: WatchiousComposeHost) {
    lateinit var computer: LiveConnection

    private val power = activity.getSystemService(PowerManager::class.java)
    private val accessibility = activity.getSystemService(AccessibilityManager::class.java)
    private val sensors = activity.getSystemService(SensorManager::class.java)
    private val vibrator = LiveVibrator(activity)
    private val ambient = LiveAmbient(activity, host, ::onChanged)
    private val readableSensors = LiveSensors(activity) { sensor, values -> computer.sendReading(sensor, values) }
    private val permissions = LivePermissions(activity, ::answer)
    private val notifications = LiveNotifications(activity)
    private val hardwareButtons = LiveHardwareButtons(activity)
    private val location = LiveLocation(activity, ::answer, ::refuse) { computer.sendFromWatch(it) }
    private val stops = mutableListOf<() -> Unit>()
    @Volatile private var appState = "Inactive"
    @Volatile private var isWorn: Boolean? = null

    private val isVirtual = Build.HARDWARE == "ranchu" || Build.HARDWARE == "goldfish"

    fun start() {
        watchBroadcasts()
        watchAccessibility()
        watchTheWrist()
        val thermalListener = PowerManager.OnThermalStatusChangedListener { onChanged() }
        power.addThermalStatusListener(thermalListener)
        stops += { power.removeThermalStatusListener(thermalListener) }
        if (Build.VERSION.SDK_INT >= 36) {
            ambient.observe()
        }
    }

    fun stop() {
        stops.forEach { it() }
        stops.clear()
        readableSensors.stopAll()
        location.stopAll()
        ambient.follow(Lifecycle.State.DESTROYED)
    }

    // The activity's state, as IAppLifecycle has it.
    fun follow(state: Lifecycle.State) {
        appState = when (state) {
            Lifecycle.State.RESUMED -> "Active"
            Lifecycle.State.STARTED -> "Inactive"
            else -> "Background"
        }
        ambient.follow(state)
        if (state == Lifecycle.State.CREATED) {
            permissions.onActivityStopped()
        }
        onChanged()
    }

    fun onPermissionsResult(requestCode: Int, grantResults: IntArray) = permissions.onResult(requestCode, grantResults)

    // PreviewDevice.cs.
    fun describe(): JSONObject = JSONObject()
        .put("manufacturer", Build.MANUFACTURER)
        .put("model", Build.MODEL)
        .put("name", Settings.Global.getString(activity.contentResolver, Settings.Global.DEVICE_NAME) ?: Build.MODEL)
        .put("systemVersion", Build.VERSION.RELEASE)
        .put("isVirtual", isVirtual)
        .put("hardwareButtons", hardwareButtons.describe())

    fun settings(): Map<String, String> {
        val settings = mutableMapOf(
            "app" to appState,
            "ambient" to ambient.isAmbient.toString(),
            "powerSaving" to power.isPowerSaveMode.toString(),
            "heat" to thermalState(power.currentThermalStatus),
            "accessibility" to accessibilitySettings(),
        )
        settings += battery()
        if (!isVirtual || hardwareButtons.count > 0) {
            settings["buttons"] = hardwareButtons.count.toString()
        }
        isWorn?.let { settings["worn"] = it.toString() }
        return settings
    }

    // What the watch has of what not every one does, and the permissions that it can ask for (LiveWatch.cs).
    fun features(): List<String> = readableSensors.features + location.features + permissions.features + LiveNotifications.FEATURE +
        if (hardwareButtons.count > 0) listOf(LiveHardwareButtons.FEATURE) else emptyList()

    // A call with an id waits for an answer.
    fun call(api: String, id: Long, arguments: JSONObject) = activity.runOnUiThread {
        when (api) {
            "haptics.play" -> vibrator.play(arguments)
            "vibration.start" -> vibrator.vibrate(arguments.getLong("milliseconds"))
            "vibration.stop" -> vibrator.stop()
            "screen.keepOn" -> keepScreenOn(arguments.getBoolean("isOn"))
            "screenReader.announce" -> announce(arguments.getString("text"))
            "ambient.observe" -> ambient.observe()
            "app.showSettings" -> showSettings()
            "sensors.start" -> readableSensors.start(arguments.getString("sensor"), arguments.getString("speed"))
            "sensors.stop" -> readableSensors.stop(arguments.getString("sensor"))
            "permissions.check" -> permissions.check(id, names(arguments))
            "permissions.request" -> permissions.request(id, names(arguments))
            "location.last" -> location.last(id)
            "location.get" -> location.get(id, arguments.getString("accuracy"))
            "location.cancel" -> location.cancel(arguments.getLong("id"))
            "location.start" -> location.start(
                id, arguments.getString("accuracy"), arguments.getLong("minimumTime"), arguments.getLong("maximumDelay"))
            "location.stop" -> location.stop()
            "notifications.start" -> notifications.start(arguments.getJSONArray("channels"))
            "notifications.show" -> {
                notifications.show(arguments)
                answer(id, 1)
            }
            "notifications.cancel" -> notifications.cancel(arguments.getInt("id"))
            "notifications.cancelAll" -> notifications.cancelAll()
            // The app's Watchious is a newer one than this live host's.
            else -> {
                val text = "This live host doesn't know $api. dotnet build -t:WatchiousLive installs the app's own."
                Log.w("WatchiousLive", text)
                refuse(id, text)
            }
        }
    }

    private fun onChanged() = computer.sendWatchSettings()

    private fun answer(id: Long, result: Any?) = computer.sendFromWatch(JSONObject().put("answer", id).put("result", result ?: JSONObject.NULL))

    private fun refuse(id: Long, error: String) = computer.sendFromWatch(JSONObject().put("answer", id).put("error", error))

    private fun names(arguments: JSONObject): List<String> {
        val names = arguments.getJSONArray("names")
        return (0 until names.length()).map(names::getString)
    }

    private fun showSettings() {
        val settings = Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", activity.packageName, null))
        activity.startActivity(settings)
    }

    // WearOSPower.cs has the reasons.
    private fun battery(): Map<String, String> {
        // The broadcast is sticky: without a receiver this only returns the latest one.
        val status = activity.registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED)) ?: return emptyMap()
        val level = status.getIntExtra(BatteryManager.EXTRA_LEVEL, -1)
        val scale = status.getIntExtra(BatteryManager.EXTRA_SCALE, -1)
        if (level < 0 || scale <= 0) {
            return emptyMap()
        }
        val plugged = status.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0)
        val state = when (status.getIntExtra(BatteryManager.EXTRA_STATUS, -1)) {
            BatteryManager.BATTERY_STATUS_CHARGING -> "Charging"
            BatteryManager.BATTERY_STATUS_FULL -> "Full"
            BatteryManager.BATTERY_STATUS_DISCHARGING -> "Discharging"
            BatteryManager.BATTERY_STATUS_NOT_CHARGING -> if (plugged == 0) "Discharging" else "NotCharging"
            else -> "Unknown"
        }
        val source = when (plugged) {
            0 -> "Battery"
            BatteryManager.BATTERY_PLUGGED_AC, BatteryManager.BATTERY_PLUGGED_DOCK -> "AC"
            BatteryManager.BATTERY_PLUGGED_USB -> "Usb"
            BatteryManager.BATTERY_PLUGGED_WIRELESS -> "Wireless"
            else -> "Unknown"
        }
        return mapOf(
            "battery" to (100.0 * level / scale).roundToInt().toString(),
            "charging" to (plugged != 0).toString(),
            "batteryState" to state,
            "powerSource" to source,
        )
    }

    private fun thermalState(status: Int): String = when {
        status <= PowerManager.THERMAL_STATUS_NONE -> "Nominal"
        status <= PowerManager.THERMAL_STATUS_MODERATE -> "Fair"
        status == PowerManager.THERMAL_STATUS_SEVERE -> "Serious"
        else -> "Critical"
    }

    // The names of PreviewAccessibility, with commas between them.
    private fun accessibilitySettings(): String = listOfNotNull(
        "ReduceMotion".takeIf { isMotionReduced() },
        "HighContrast".takeIf { Build.VERSION.SDK_INT >= 36 && accessibility.isHighContrastTextEnabled },
        "ScreenReader".takeIf { accessibility.isTouchExplorationEnabled },
    ).joinToString(",")

    private fun isMotionReduced(): Boolean {
        val resolver = activity.contentResolver
        val isWearReduceMotionOn = try {
            Settings.Global.getInt(resolver, REDUCE_MOTION, 0) == 1
        } catch (_: SecurityException) {
            false
        }
        return isWearReduceMotionOn || Settings.Global.getFloat(resolver, Settings.Global.ANIMATOR_DURATION_SCALE, 1f) == 0f
    }

    private fun watchBroadcasts() {
        val receiver = object : BroadcastReceiver() {
            override fun onReceive(context: Context, intent: Intent) = onChanged()
        }
        val filter = IntentFilter(Intent.ACTION_BATTERY_CHANGED).apply { addAction(PowerManager.ACTION_POWER_SAVE_MODE_CHANGED) }
        activity.registerReceiver(receiver, filter)
        stops += { activity.unregisterReceiver(receiver) }
    }

    private fun watchAccessibility() {
        val observer = object : ContentObserver(Handler(Looper.getMainLooper())) {
            override fun onChange(selfChange: Boolean) = onChanged()
        }
        listOf(REDUCE_MOTION, Settings.Global.ANIMATOR_DURATION_SCALE).forEach {
            activity.contentResolver.registerContentObserver(Settings.Global.getUriFor(it), false, observer)
        }
        stops += { activity.contentResolver.unregisterContentObserver(observer) }

        val screenReaderListener = AccessibilityManager.TouchExplorationStateChangeListener { onChanged() }
        accessibility.addTouchExplorationStateChangeListener(screenReaderListener)
        stops += { accessibility.removeTouchExplorationStateChangeListener(screenReaderListener) }

        if (Build.VERSION.SDK_INT >= 36) {
            val contrastListener = AccessibilityManager.HighContrastTextStateChangeListener { onChanged() }
            accessibility.addHighContrastTextStateChangeListener(activity.mainExecutor, contrastListener)
            stops += { accessibility.removeHighContrastTextStateChangeListener(contrastListener) }
        }
    }

    private fun watchTheWrist() {
        val sensor = sensors.getDefaultSensor(Sensor.TYPE_LOW_LATENCY_OFFBODY_DETECT) ?: return
        val listener = object : SensorEventListener {
            override fun onSensorChanged(event: SensorEvent) {
                isWorn = event.values[0] != 0f
                onChanged()
            }

            override fun onAccuracyChanged(sensor: Sensor, accuracy: Int) = Unit
        }
        sensors.registerListener(listener, sensor, SensorManager.SENSOR_DELAY_NORMAL)
        stops += { sensors.unregisterListener(listener) }
    }

    private fun keepScreenOn(isOn: Boolean) {
        if (isOn) {
            activity.window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        } else {
            activity.window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        }
    }

    private fun announce(text: String) {
        // Android throws when nobody listens.
        if (!accessibility.isEnabled) {
            return
        }
        @Suppress("DEPRECATION")
        val announcement = AccessibilityEvent.obtain(AccessibilityEvent.TYPE_ANNOUNCEMENT)
        announcement.packageName = activity.packageName
        announcement.text.add(text)
        accessibility.sendAccessibilityEvent(announcement)
    }

    private companion object {
        // Wear OS' own setting, which has no name in Android's API.
        const val REDUCE_MOTION = "reduce_motion"
    }
}
