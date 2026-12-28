package com.kebechet.watchious.maps

import android.graphics.Bitmap
import android.graphics.Paint
import androidx.compose.foundation.Canvas
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import kotlin.math.floor
import kotlin.math.pow

private val GROUND = Color(0xFF16181C)
private val GRID = Color(0xFF26292F)

internal val USER_COLOR = Color(0xFF4285F4)
private val PIN_WIDTH = 22.dp
internal val PIN_HEIGHT = 30.dp

internal data class MapPin(val id: Int, val place: Place, val label: String, val color: Color, val click: (() -> Unit)?)

internal data class MapLine(val id: Int, val path: List<Place>, val color: Color, val width: Dp)

// The map without streets: as long as Google's has none to show, and on the dimmed screen, where Google's would leave out the pins and lines.
@Composable
internal fun MapSketch(spot: () -> MapSpot?, area: Area, lines: List<MapLine>, pins: List<MapPin>, user: Place?, isDimmed: Boolean, modifier: Modifier) {
    val density = LocalDensity.current
    val pictures = remember(density, isDimmed) { mutableMapOf<Color, ImageBitmap>() }
    Canvas(modifier) {
        drawRect(if (isDimmed) Color.Black else GROUND)
        val spot = spot() ?: return@Canvas
        if (!isDimmed) {
            drawGrid(spot, area)
        }
        lines.forEach { line ->
            val width = if (isDimmed) 1.5.dp else line.width
            drawPath(pathOf(line.path, spot, area), line.color, style = Stroke(width.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
        }
        user?.let {
            val middle = offset(spot.toScreen(it, area))
            if (isDimmed) {
                drawCircle(USER_COLOR, 5.dp.toPx(), middle, style = Stroke(1.5.dp.toPx()))
            } else {
                drawCircle(Color.White, 8.dp.toPx(), middle)
                drawCircle(USER_COLOR, 6.dp.toPx(), middle)
            }
        }
        pins.forEach { pin ->
            val picture = pictures.getOrPut(pin.color) { drawPin(pin.color, density, isDimmed).asImageBitmap() }
            val tip = offset(spot.toScreen(pin.place, area))
            drawImage(picture, Offset(tip.x - picture.width / 2f, tip.y - picture.height))
        }
    }
}

private fun DrawScope.offset(point: Point) = Offset(point.x.dp.toPx(), point.y.dp.toPx())

private fun DrawScope.pathOf(places: List<Place>, spot: MapSpot, area: Area) = Path().apply {
    places.forEachIndexed { index, place ->
        val point = offset(spot.toScreen(place, area))
        if (index == 0) moveTo(point.x, point.y) else lineTo(point.x, point.y)
    }
}

// Shows that the map moves and zooms. Its lines stay at the same places.
private fun DrawScope.drawGrid(spot: MapSpot, area: Area) {
    val step = 64 * 2.0.pow(spot.zoom - floor(spot.zoom))
    val origin = spot.toScreen(Place(0.0, 0.0), area)
    val stroke = 1.dp.toPx()
    var x = origin.x.mod(step)
    while (x < area.width) {
        drawRect(GRID, Offset(x.dp.toPx(), 0f), Size(stroke, size.height))
        x += step
    }
    var y = origin.y.mod(step)
    while (y < area.height) {
        drawRect(GRID, Offset(0f, y.dp.toPx()), Size(size.width, stroke))
        y += step
    }
}

// Google's own pin comes only in the colors of the rainbow. The tip of this one is in the middle of its lower edge, as with Google's.
internal fun drawPin(color: Color, density: Density, isDimmed: Boolean = false): Bitmap {
    val width = with(density) { PIN_WIDTH.toPx() }
    val height = with(density) { PIN_HEIGHT.toPx() }
    val outline = with(density) { 1.5.dp.toPx() }
    val radius = width / 2 - outline
    val shape = android.graphics.Path().apply {
        // Its sides leave the circle this many degrees from the lowest point.
        arcTo(outline, outline, width - outline, outline + 2 * radius, 90f + 50f, 260f, true)
        lineTo(width / 2, height - outline)
        close()
    }
    val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply { strokeJoin = Paint.Join.ROUND }
    return Bitmap.createBitmap(width.toInt(), height.toInt(), Bitmap.Config.ARGB_8888).also { bitmap ->
        val canvas = android.graphics.Canvas(bitmap)
        paint.color = if (isDimmed) Color.Black.toArgb() else color.toArgb()
        canvas.drawPath(shape, paint)
        paint.color = if (isDimmed) color.toArgb() else Color.White.toArgb()
        canvas.drawCircle(width / 2, outline + radius, radius / 3, paint)
        paint.style = Paint.Style.STROKE
        paint.strokeWidth = outline
        canvas.drawPath(shape, paint)
    }
}
