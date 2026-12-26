package com.kebechet.watchious.live

import android.annotation.SuppressLint
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.location.Criteria
import android.location.Location
import android.location.LocationListener
import android.location.LocationManager
import android.location.LocationRequest
import android.os.Build
import android.os.Bundle
import android.os.CancellationSignal
import android.os.Looper
import org.json.JSONObject
import java.time.Instant
import java.util.function.Consumer

// IGeolocation. In an app without live mode WearOSGeolocation.cs does this, and has the reasons. The computer has asked for the
// permission before, and counts the time. Main thread, but for features.
@SuppressLint("MissingPermission")
internal class LiveLocation(
    private val context: Context,
    private val onAnswered: (Long, Any?) -> Unit,
    private val onRefused: (Long, String) -> Unit,
    private val send: (JSONObject) -> Unit,
) {
    private val manager = context.getSystemService(LocationManager::class.java)
    // By the question's number: what ends the search.
    private val searches = mutableMapOf<Long, () -> Unit>()
    private var stopListening: (() -> Unit)? = null

    val features: List<String> get() = listOfNotNull(
        "Location".takeIf { hasFusedProvider() || manager.allProviders.any { it != LocationManager.PASSIVE_PROVIDER } },
        "Gps".takeIf { context.packageManager.hasSystemFeature(PackageManager.FEATURE_LOCATION_GPS) },
    )

    fun last(id: Long) = refusable(id) {
        onAnswered(id, enabledProviders().mapNotNull(manager::getLastKnownLocation).maxByOrNull { it.time }?.let(::write))
    }

    fun get(id: Long, accuracy: String) = refusable(id) {
        val provider = chooseProvider(accuracy) ?: return@refusable onAnswered(id, null)
        val found = Consumer<Location?> { location ->
            searches.remove(id)?.let { end ->
                end()
                onAnswered(id, location?.let(::write))
            }
        }
        if (Build.VERSION.SDK_INT < 31 && provider == FUSED_PROVIDER) {
            val listener = Listener({ found.accept(it) }, { found.accept(null) })
            searches[id] = { manager.removeUpdates(listener) }
            requestUpdates(provider, accuracy, 0, 0, listener)
            return@refusable
        }
        val signal = CancellationSignal()
        searches[id] = signal::cancel
        if (Build.VERSION.SDK_INT >= 31) {
            val request = LocationRequest.Builder(0).setQuality(quality(accuracy)).build()
            manager.getCurrentLocation(provider, request, signal, context.mainExecutor, found)
        } else {
            manager.getCurrentLocation(provider, signal, context.mainExecutor, found)
        }
    }

    fun cancel(id: Long) {
        searches.remove(id)?.invoke()
    }

    fun start(id: Long, accuracy: String, minimumTime: Long, maximumDelay: Long) = refusable(id) {
        stop()
        val provider = chooseProvider(accuracy) ?: return@refusable onAnswered(id, false)
        val listener = Listener(
            { send(JSONObject().put("location", write(it))) },
            { send(JSONObject().put("locationFailed", "PositionUnavailable")) },
        )
        requestUpdates(provider, accuracy, minimumTime, maximumDelay, listener)
        val stopFlushing = if (Build.VERSION.SDK_INT >= 31 && maximumDelay > 0) flushWhenTheScreenComesOn(provider, listener) else null
        stopListening = {
            manager.removeUpdates(listener)
            stopFlushing?.invoke()
        }
        onAnswered(id, true)
    }

    fun stop() {
        stopListening?.invoke()
        stopListening = null
    }

    fun stopAll() {
        stop()
        searches.values.toList().forEach { it() }
        searches.clear()
    }

    // The user can have allowed only the approximate location, and then GPS isn't for the app.
    private fun refusable(id: Long, action: () -> Unit) {
        try {
            action()
        } catch (exception: SecurityException) {
            searches.remove(id)
            onRefused(id, "The app isn't allowed this location provider: ${exception.message}")
        }
    }

    // Android 11 has it too, but lists it nowhere.
    private fun hasFusedProvider(): Boolean =
        if (Build.VERSION.SDK_INT >= 31) FUSED_PROVIDER in manager.allProviders else manager.getProvider(FUSED_PROVIDER) != null

    private fun enabledProviders(): List<String> {
        val providers = manager.getProviders(true)
        return if (Build.VERSION.SDK_INT < 31 && hasFusedProvider()) providers + FUSED_PROVIDER else providers
    }

    private fun chooseProvider(accuracy: String): String? {
        val preferred = if (isHigh(accuracy)) {
            listOf(LocationManager.GPS_PROVIDER, FUSED_PROVIDER, LocationManager.NETWORK_PROVIDER)
        } else {
            listOf(FUSED_PROVIDER, LocationManager.NETWORK_PROVIDER, LocationManager.GPS_PROVIDER)
        }
        val enabled = enabledProviders()
        return preferred.firstOrNull { it in enabled }
    }

    // Android 11 gives the fused provider to a request by criteria, and takes no other one at a chosen accuracy.
    private fun requestUpdates(provider: String, accuracy: String, interval: Long, maximumDelay: Long, listener: LocationListener) {
        if (Build.VERSION.SDK_INT >= 31) {
            val request = LocationRequest.Builder(interval).setQuality(quality(accuracy)).setMaxUpdateDelayMillis(maximumDelay).build()
            manager.requestLocationUpdates(provider, request, context.mainExecutor, listener)
        } else if (provider == FUSED_PROVIDER) {
            val criteria = Criteria()
            if (!isLow(accuracy)) {
                criteria.accuracy = if (isHigh(accuracy)) Criteria.ACCURACY_FINE else Criteria.ACCURACY_COARSE
            }
            manager.requestLocationUpdates(interval, 0f, criteria, context.mainExecutor, listener)
        } else {
            manager.requestLocationUpdates(provider, interval, 0f, listener, Looper.getMainLooper())
        }
    }

    @androidx.annotation.RequiresApi(31)
    private fun flushWhenTheScreenComesOn(provider: String, listener: LocationListener): () -> Unit {
        val receiver = object : BroadcastReceiver() {
            override fun onReceive(context: Context, intent: Intent) = manager.requestFlush(provider, listener, 0)
        }
        context.registerReceiver(receiver, IntentFilter(Intent.ACTION_SCREEN_ON))
        return { context.unregisterReceiver(receiver) }
    }

    @androidx.annotation.RequiresApi(31)
    private fun quality(accuracy: String): Int = when {
        isHigh(accuracy) -> LocationRequest.QUALITY_HIGH_ACCURACY
        isLow(accuracy) -> LocationRequest.QUALITY_LOW_POWER
        else -> LocationRequest.QUALITY_BALANCED_POWER_ACCURACY
    }

    private fun isHigh(accuracy: String) = accuracy == "High" || accuracy == "Best"

    private fun isLow(accuracy: String) = accuracy == "Low" || accuracy == "Lowest"

    // The names of Watchious.Essentials' Location. One that is missing is unknown.
    private fun write(location: Location) = JSONObject()
        .put("latitude", location.latitude)
        .put("longitude", location.longitude)
        .put("timestamp", Instant.ofEpochMilli(location.time).toString())
        .putOpt("altitude", location.altitude.takeIf { location.hasAltitude() })
        .putOpt("accuracy", location.accuracy.toDouble().takeIf { location.hasAccuracy() })
        .putOpt("verticalAccuracy", location.verticalAccuracyMeters.toDouble().takeIf { location.hasVerticalAccuracy() })
        .putOpt("speed", location.speed.toDouble().takeIf { location.hasSpeed() })
        .putOpt("course", location.bearing.toDouble().takeIf { location.hasBearing() })

    private class Listener(private val onLocation: (Location) -> Unit, private val onDisabled: () -> Unit) : LocationListener {
        override fun onLocationChanged(location: Location) = onLocation(location)

        override fun onProviderDisabled(provider: String) = onDisabled()

        override fun onProviderEnabled(provider: String) = Unit

        @Deprecated("Android 10 and older call it, and its default doesn't exist there.")
        override fun onStatusChanged(provider: String?, status: Int, extras: Bundle?) = Unit
    }

    private companion object {
        // LocationManager.FUSED_PROVIDER is there from Android 12 on.
        const val FUSED_PROVIDER = "fused"
    }
}
