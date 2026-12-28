package com.kebechet.watchious.maps

import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.view.View
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.google.android.gms.maps.CameraUpdateFactory
import com.google.android.gms.maps.GoogleMap
import com.google.android.gms.maps.GoogleMapOptions
import com.google.android.gms.maps.MapView
import com.google.android.gms.maps.model.BitmapDescriptorFactory
import com.google.android.gms.maps.model.JointType
import com.google.android.gms.maps.model.LatLng
import com.google.android.gms.maps.model.MapColorScheme
import com.google.android.gms.maps.model.Marker
import com.google.android.gms.maps.model.MarkerOptions
import com.google.android.gms.maps.model.Polyline
import com.google.android.gms.maps.model.PolylineOptions
import com.google.android.gms.maps.model.RoundCap
import kotlinx.coroutines.flow.filterNotNull

private val KEYS = listOf("com.google.android.geo.API_KEY", "com.google.android.maps.v2.API_KEY")

// Google's map throws without one, and with a wrong one it draws an empty screen over and over.
internal fun Context.hasMapsKey(): Boolean {
    val values = packageManager.getApplicationInfo(packageName, PackageManager.GET_META_DATA).metaData ?: return false
    return KEYS.any { !values.getString(it).isNullOrBlank() }
}

// Google's map, which only draws. Until it has checked its key over the network it shows nothing at all, also none of its pins and lines.
@Composable
internal fun GoogleStreets(
    spot: () -> MapSpot?,
    lines: List<MapLine>,
    pins: List<MapPin>,
    location: WatchLocation,
    showsUser: Boolean,
    type: String?,
    // From the edges to Google's logo.
    margin: Dp,
    isDimmed: Boolean,
    onLoaded: () -> Unit,
) {
    val context = LocalContext.current
    val view = remember(context) {
        val options = GoogleMapOptions()
            .mapColorScheme(MapColorScheme.DARK)
            .compassEnabled(false)
            .mapToolbarEnabled(false)
            .zoomControlsEnabled(false)
        // TalkBack finds the pins that WatchiousMap puts over it.
        MapView(context, options).apply { importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS }
    }
    var map by remember(view) { mutableStateOf<GoogleMap?>(null) }
    val loaded by rememberUpdatedState(onLoaded)
    LifecycleOf(view, isDimmed)
    DisposableEffect(view) {
        view.getMapAsync { map = it }
        onDispose { }
    }
    AndroidView({ view }, Modifier.fillMaxSize())

    val google = map ?: return
    LaunchedEffect(google) {
        google.uiSettings.setAllGesturesEnabled(false)
        google.uiSettings.isMyLocationButtonEnabled = false
        google.setLocationSource(location)
        google.setOnMapLoadedCallback { loaded() }
        snapshotFlow(spot).filterNotNull().collect {
            google.moveCamera(CameraUpdateFactory.newLatLngZoom(it.center.toLatLng(), it.zoom.toFloat()))
        }
    }
    LaunchedEffect(google, type) {
        google.mapType = when (type) {
            "Satellite" -> GoogleMap.MAP_TYPE_SATELLITE
            "Hybrid" -> GoogleMap.MAP_TYPE_HYBRID
            else -> GoogleMap.MAP_TYPE_NORMAL
        }
    }
    ShowUser(google, showsUser)
    val padding = with(LocalDensity.current) { margin.roundToPx() }
    LaunchedEffect(google, padding) { google.setPadding(padding, padding, padding, padding) }
    lines.forEach { key(it.id) { GoogleLine(google, it) } }
    pins.forEach { key(it.id) { GooglePin(google, it) } }
}

// C# shows the user only once the location is allowed.
@SuppressLint("MissingPermission")
@Composable
private fun ShowUser(map: GoogleMap, showsUser: Boolean) {
    LaunchedEffect(map, showsUser) { map.isMyLocationEnabled = showsUser }
}

@Composable
private fun GooglePin(map: GoogleMap, pin: MapPin) {
    val density = LocalDensity.current
    val icon = remember(map, pin.color, density) { BitmapDescriptorFactory.fromBitmap(drawPin(pin.color, density)) }
    val marker = remember(map) { arrayOfNulls<Marker>(1) }
    DisposableEffect(map) {
        marker[0] = map.addMarker(MarkerOptions().position(pin.place.toLatLng()).icon(icon))
        onDispose { marker[0]?.remove() }
    }
    SideEffect {
        marker[0]?.position = pin.place.toLatLng()
        marker[0]?.setIcon(icon)
    }
}

@Composable
private fun GoogleLine(map: GoogleMap, line: MapLine) {
    val width = with(LocalDensity.current) { line.width.toPx() }
    val shape = remember(map) { arrayOfNulls<Polyline>(1) }
    DisposableEffect(map) {
        shape[0] = map.addPolyline(PolylineOptions().startCap(RoundCap()).endCap(RoundCap()).jointType(JointType.ROUND))
        onDispose { shape[0]?.remove() }
    }
    LaunchedEffect(map, line, width) {
        shape[0]?.color = line.color.toArgb()
        shape[0]?.width = width
        shape[0]?.points = line.path.map { it.toLatLng() }
    }
}

// Google's map wants to hear of all of it. On the dimmed screen it rests under the sketch.
@Composable
private fun LifecycleOf(map: MapView, isResting: Boolean) {
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    val state = remember(map) { MapState(map) }
    DisposableEffect(state, lifecycle, isResting) {
        val most = if (isResting) Lifecycle.State.STARTED else Lifecycle.State.RESUMED
        state.moveTo(minOf(lifecycle.currentState, most))
        val observer = LifecycleEventObserver { _, event -> state.moveTo(minOf(event.targetState, most)) }
        lifecycle.addObserver(observer)
        onDispose { lifecycle.removeObserver(observer) }
    }
    DisposableEffect(state) { onDispose { state.moveTo(Lifecycle.State.DESTROYED) } }
}

private class MapState(private val map: MapView) {
    private var state = Lifecycle.State.INITIALIZED

    // One step after the other, and never below what a map can come back from, unless it ends.
    fun moveTo(target: Lifecycle.State) {
        while (state != target && state != Lifecycle.State.DESTROYED) {
            val event = (if (state < target) Lifecycle.Event.upFrom(state) else Lifecycle.Event.downFrom(state)) ?: return
            when (event) {
                Lifecycle.Event.ON_CREATE -> map.onCreate(null)
                Lifecycle.Event.ON_START -> map.onStart()
                Lifecycle.Event.ON_RESUME -> map.onResume()
                Lifecycle.Event.ON_PAUSE -> map.onPause()
                Lifecycle.Event.ON_STOP -> map.onStop()
                Lifecycle.Event.ON_DESTROY -> map.onDestroy()
                Lifecycle.Event.ON_ANY -> {}
            }
            state = event.targetState
        }
    }
}

private fun Place.toLatLng() = LatLng(latitude, longitude)
