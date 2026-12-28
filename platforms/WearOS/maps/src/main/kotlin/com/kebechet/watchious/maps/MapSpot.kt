package com.kebechet.watchious.maps

import kotlin.math.PI
import kotlin.math.asinh
import kotlin.math.atan
import kotlin.math.ln
import kotlin.math.min
import kotlin.math.pow
import kotlin.math.sinh
import kotlin.math.tan

// Google's zoom levels: at 0 the world is this many dp wide, and twice as many at each next one.
private const val WORLD_WIDTH = 256.0

private const val FARTHEST = 1.0
internal const val CLOSEST = 20.0

// Where the square map of the world ends.
private const val LAST_LATITUDE = 85.05

// In dp, from the upper left corner of the map.
internal data class Point(val x: Double, val y: Double)

internal data class Area(val width: Double, val height: Double)

// A place on the square map of the world, from 0 to 1. Google's map and the watch's sketch of one both draw it like this.
private data class Mercator(val x: Double, val y: Double) {
    fun toPlace(): Place = Place(Math.toDegrees(atan(sinh(PI * (1 - 2 * y)))), (x - Math.floor(x)) * 360 - 180)
}

private fun Place.toMercator(): Mercator {
    val latitude = Math.toRadians(latitude.coerceIn(-LAST_LATITUDE, LAST_LATITUDE))
    return Mercator((longitude + 180) / 360, (1 - asinh(tan(latitude)) / PI) / 2)
}

// What a map shows: the place in its middle, and from how close.
internal data class MapSpot(val center: Place, val zoom: Double) {
    private val scale get() = WORLD_WIDTH * 2.0.pow(zoom)

    fun toScreen(place: Place, area: Area): Point {
        val middle = center.toMercator()
        val point = place.toMercator()
        // The shorter way, which can go over the 180th meridian.
        val east = (point.x - middle.x).let { it - Math.rint(it) }
        return Point(area.width / 2 + east * scale, area.height / 2 + (point.y - middle.y) * scale)
    }

    // The map goes along with the finger.
    fun moved(right: Double, down: Double): MapSpot {
        val middle = center.toMercator()
        return copy(center = Mercator(middle.x - right / scale, (middle.y - down / scale).coerceIn(0.0, 1.0)).toPlace())
    }

    // What is at the point, from the middle of the map, stays there.
    fun zoomed(levels: Double, right: Double = 0.0, down: Double = 0.0): MapSpot {
        val closer = copy(zoom = (zoom + levels).coerceIn(FARTHEST, CLOSEST))
        val share = 1 - scale / closer.scale
        val middle = center.toMercator()
        return closer.copy(center = Mercator(middle.x + right / scale * share, (middle.y + down / scale * share).coerceIn(0.0, 1.0)).toPlace())
    }

    fun visible(area: Area): Span {
        val middle = center.toMercator()
        val north = Mercator(0.0, (middle.y - area.height / 2 / scale).coerceIn(0.0, 1.0)).toPlace().latitude
        val south = Mercator(0.0, (middle.y + area.height / 2 / scale).coerceIn(0.0, 1.0)).toPlace().latitude
        return Span(Place((north + south) / 2, center.longitude), north - south, min(360.0, area.width / scale * 360))
    }

    // A part of the way to another one, for an animation.
    fun towards(other: MapSpot, share: Double): MapSpot {
        val from = center.toMercator()
        val to = other.center.toMercator()
        val east = (to.x - from.x).let { it - Math.rint(it) }
        return MapSpot(Mercator(from.x + east * share, from.y + (to.y - from.y) * share).toPlace(), zoom + (other.zoom - zoom) * share)
    }

    companion object {
        // Shows all of the span in the area, with nothing of it cut off.
        fun of(span: Span, area: Area): MapSpot {
            val north = Place(span.center.latitude + span.latitudes / 2, 0.0).toMercator().y
            val south = Place(span.center.latitude - span.latitudes / 2, 0.0).toMercator().y
            val zoom = min(area.width / (span.longitudes / 360), area.height / (south - north)) / WORLD_WIDTH
            val middle = Mercator(span.center.toMercator().x, (north + south) / 2)
            return MapSpot(middle.toPlace(), (ln(zoom) / ln(2.0)).coerceIn(FARTHEST, CLOSEST))
        }
    }
}
