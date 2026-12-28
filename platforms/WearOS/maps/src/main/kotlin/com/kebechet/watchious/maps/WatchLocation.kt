package com.kebechet.watchious.maps

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.location.Location
import android.location.LocationListener
import android.location.LocationManager
import android.location.LocationRequest
import android.os.Build
import android.os.Looper
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.google.android.gms.maps.LocationSource

private const val INTERVAL_MS = 1000L

// Where the user is, also for Google's blue dot.
internal class WatchLocation(private val context: Context) : LocationSource, LocationListener {
    private val manager = context.getSystemService(LocationManager::class.java)
    private var google: LocationSource.OnLocationChangedListener? = null
    private var last: Location? = null

    var place: Place? by mutableStateOf(null)
        private set

    // C# shows the user only once the location is allowed.
    @SuppressLint("MissingPermission")
    fun start() {
        providers().forEach { provider ->
            manager.getLastKnownLocation(provider)?.let { onLocationChanged(it) }
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                // Wear OS turns its GPS on only for this.
                val request = LocationRequest.Builder(INTERVAL_MS).setQuality(LocationRequest.QUALITY_HIGH_ACCURACY).build()
                manager.requestLocationUpdates(provider, request, context.mainExecutor, this)
            } else {
                manager.requestLocationUpdates(provider, INTERVAL_MS, 0f, this, Looper.getMainLooper())
            }
        }
    }

    fun stop() {
        manager.removeUpdates(this)
    }

    override fun onLocationChanged(location: Location) {
        last = location
        place = Place(location.latitude, location.longitude)
        google?.onLocationChanged(location)
    }

    override fun activate(listener: LocationSource.OnLocationChangedListener) {
        google = listener
        last?.let { listener.onLocationChanged(it) }
    }

    override fun deactivate() {
        google = null
    }

    private fun providers(): List<String> {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S && manager.hasProvider(LocationManager.FUSED_PROVIDER)) {
            return listOf(LocationManager.FUSED_PROVIDER)
        }

        val isExact = context.checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED
        return listOfNotNull(LocationManager.GPS_PROVIDER.takeIf { isExact }, LocationManager.NETWORK_PROVIDER)
            .filter { it in manager.allProviders }
    }
}
