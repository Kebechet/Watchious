package com.kebechet.watchious.maps

import android.util.Log
import androidx.compose.animation.core.animate
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.absoluteOffset
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.AbsoluteAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.layout
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleStartEffect
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Text
import com.kebechet.watchious.host.WatchiousNativeView
import kotlin.math.abs
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

// A turn of the crown that scrolls a list by this many pixels zooms by one level.
private const val PIXELS_PER_ZOOM = 200.0

// The largest square in a round screen has this much of its width on each side.
private const val ROUND_MARGIN = 0.147f
private val MARGIN = 16.dp

// The time is over the map.
private val TIME_HEIGHT = 28.dp

private val PIN_TARGET = 44.dp
private val PIN_COLOR = Color(0xFFEA4335)
private const val DEFAULT_STROKE_WIDTH = 4f

// The Map of C# (Map.cs): Google's own, or without its streets a sketch. The finger moves it, and the crown zooms.
@Composable
internal fun WatchiousMap(view: WatchiousNativeView) {
    val camera = rememberSaveable(saver = MapCamera.Saver) { MapCamera() }
    val context = LocalContext.current
    val density = LocalDensity.current
    val isDimmed = view.isAmbient
    var size by remember { mutableStateOf<Area?>(null) }
    var chosen by remember { mutableStateOf<Int?>(null) }

    val region = view.attribute("Region")
    val isFollowing = view.attribute("IsFollowingUser") == "true"
    SideEffect { camera.update(region, isFollowing) }
    val showsUser = view.attribute("IsShowingUser") == "true"
    val location = remember(context) { WatchLocation(context) }
    LifecycleStartEffect(location, showsUser) {
        if (showsUser) {
            location.start()
        }
        onStopOrDispose { location.stop() }
    }
    val user = location.place.takeIf { showsUser }
    val lines = linesOf(view)
    val pins = pinsOf(view)

    val isRound = view.isFullScreen && context.resources.configuration.isScreenRound
    val margin = if (isRound) ((size?.width ?: 0.0) * ROUND_MARGIN).dp else MARGIN
    // What a region has room in.
    val room = size?.let { Area(it.width - 2 * margin.value, it.height - 2 * margin.value) }?.takeIf { it.width > 0 && it.height > 0 }
    if (room != null) {
        val target = camera.target(room, pins.map { it.place } + lines.flatMap { it.path }, user)
        LaunchedEffect(target, camera.isHeld) {
            if (target != null && !camera.isHeld) {
                camera.goTo(target, room, isAnimated = !isDimmed)
            }
        }
    }

    val touch = rememberTouch(view, camera, room, onTap = { chosen = null })
    val canScroll = view.attribute("IsScrollEnabled") != "false"
    val canZoom = view.attribute("IsZoomEnabled") != "false"
    var turns by remember { mutableIntStateOf(0) }
    LaunchedEffect(turns) {
        if (turns > 0) {
            delay(300)
            touch.onEnd()
        }
    }
    val crown = view.crown { pixels ->
        if (canZoom) {
            camera.zoom(pixels / PIXELS_PER_ZOOM)
            turns++
        }
    }

    Box(
        Modifier.fillMaxSize()
            .clipToBounds()
            .onSizeChanged { size = with(density) { Area(it.width.toDp().value.toDouble(), it.height.toDp().value.toDouble()) } }
            .then(crown)
            .mapGestures(touch, canScroll, canZoom),
        contentAlignment = AbsoluteAlignment.TopLeft,
    ) {
        val area = size ?: return@Box
        var hasStreets by remember { mutableStateOf(false) }
        if (remember(context) { context.hasStreets() }) {
            GoogleStreets({ camera.spot }, lines, pins, location, showsUser, view.attribute("MapType"), margin, isDimmed, onLoaded = { hasStreets = true })
        }
        if (!hasStreets || isDimmed) {
            MapSketch({ camera.spot }, area, lines, pins, user, isDimmed, Modifier.fillMaxSize())
        }
        pins.forEach { pin ->
            key(pin.id) {
                PinTarget(pin, { camera.spot }, area) {
                    chosen = pin.id
                    pin.click?.invoke()
                }
            }
        }
        pins.firstOrNull { it.id == chosen && !isDimmed }?.let { PinLabel(it, { camera.spot }, area, if (view.isFullScreen) TIME_HEIGHT else 0.dp) }
    }
}

private fun android.content.Context.hasStreets(): Boolean = hasMapsKey().also {
    if (!it) {
        Log.w("Watchious", "The Map has no streets on Wear OS until the app's project has a key for Google Maps, <WatchiousGoogleMapsKey>: https://github.com/Kebechet/Watchious#a-map")
    }
}

// Both on the watch's map and in what the app hears of it.
@Composable
private fun rememberTouch(view: WatchiousNativeView, camera: MapCamera, room: Area?, onTap: () -> Unit): MapTouch {
    val scope = rememberCoroutineScope()
    return object : MapTouch {
        override fun onHeld(isHeld: Boolean) {
            camera.isHeld = isHeld
        }

        override fun onMove(right: Double, down: Double) = camera.move(right, down, view::dispatch)

        override fun onZoom(levels: Double, right: Double, down: Double) = camera.zoom(levels, right, down)

        override fun onEnd() {
            room?.let { camera.report(it, view::dispatch) }
        }

        override fun onTap() = onTap()

        override fun onDoubleTap(right: Double, down: Double) {
            scope.launch {
                var last = 0f
                animate(0f, 1f, animationSpec = tween(250)) { value, _ ->
                    camera.zoom((value - last).toDouble(), right, down)
                    last = value
                }
                onEnd()
            }
        }
    }
}

private suspend fun MapCamera.goTo(target: MapSpot, area: Area, isAnimated: Boolean) {
    val from = spot
    val way = from?.toScreen(target.center, area)
    val isFar = way == null || abs(way.x) > 3 * area.width || abs(way.y) > 3 * area.height
    if (from == null || isFar || !isAnimated) {
        spot = target
        return
    }

    animate(0f, 1f, animationSpec = tween(500)) { value, _ -> spot = from.towards(target, value.toDouble()) }
}

@Composable
private fun linesOf(view: WatchiousNativeView): List<MapLine> = view.parts.filter { it.name == "Polyline" }.map { line ->
    // Reading a long way again for each new position of the user would take longer than drawing it.
    val pieces = generateSequence(0) { it + 1 }.map { line.attribute("Path$it") }.takeWhile { it != null }.toList()
    val path = remember(pieces) { MapText.path(pieces.filterNotNull()) }
    MapLine(line.id, path, line.color("StrokeColor") ?: USER_COLOR, (line.attribute("StrokeWidth")?.toFloatOrNull() ?: DEFAULT_STROKE_WIDTH).dp)
}

@Composable
private fun pinsOf(view: WatchiousNativeView): List<MapPin> = view.parts.filter { it.name == "Pin" }.mapNotNull { pin ->
    val color = pin.color("Color") ?: PIN_COLOR
    MapText.place(pin.attribute("Location"))?.let { place ->
        MapPin(pin.id, place, pin.attribute("Label").orEmpty(), color) { pin.dispatch("clicked") }
    }
}

// What the finger and TalkBack find a pin by.
@Composable
private fun PinTarget(pin: MapPin, spot: () -> MapSpot?, area: Area, onClick: () -> Unit) {
    val place = Modifier.absoluteOffset {
        spot()?.toScreen(pin.place, area)?.let { offset(it, -PIN_TARGET / 2, -PIN_TARGET + (PIN_TARGET - PIN_HEIGHT) / 2) } ?: IntOffset.Zero
    }
    Box(
        place.size(PIN_TARGET)
            .clickable(interactionSource = null, indication = null, onClick = onClick)
            .semantics { contentDescription = pin.label },
    )
}

// Above its pin, or below it where the time is.
@Composable
private fun PinLabel(pin: MapPin, spot: () -> MapSpot?, area: Area, top: Dp) {
    if (pin.label.isEmpty()) {
        return
    }

    val place = Modifier.layout { measurable, constraints ->
        val text = measurable.measure(constraints.copy(minWidth = 0, minHeight = 0))
        layout(constraints.maxWidth, constraints.maxHeight) {
            val tip = spot()?.toScreen(pin.place, area)?.let { offset(it, 0.dp, 0.dp) } ?: return@layout
            val gap = 4.dp.roundToPx()
            val last = (constraints.maxWidth - text.width - gap).coerceAtLeast(gap)
            val above = tip.y - PIN_HEIGHT.roundToPx() - gap - text.height
            text.place((tip.x - text.width / 2).coerceIn(gap, last), if (above < top.roundToPx()) tip.y + gap else above)
        }
    }
    Text(
        pin.label,
        place.widthIn(max = 140.dp)
            .background(MaterialTheme.colorScheme.surfaceContainerHigh, RoundedCornerShape(12.dp))
            .padding(horizontal = 10.dp, vertical = 4.dp),
        color = MaterialTheme.colorScheme.onSurface,
        style = MaterialTheme.typography.labelMedium,
        textAlign = TextAlign.Center,
        maxLines = 2,
        overflow = TextOverflow.Ellipsis,
    )
}

private fun Density.offset(point: Point, right: Dp, down: Dp) =
    IntOffset((point.x.dp + right).roundToPx(), (point.y.dp + down).roundToPx())
