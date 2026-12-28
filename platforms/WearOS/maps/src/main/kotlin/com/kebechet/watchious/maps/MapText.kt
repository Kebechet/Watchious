package com.kebechet.watchious.maps

import kotlin.math.abs
import kotlin.math.roundToLong

internal data class Place(val latitude: Double, val longitude: Double)

// A part of the world, around its middle.
internal data class Span(val center: Place, val latitudes: Double, val longitudes: Double)

// Whole millionths of a degree (MapText.cs).
internal object MapText {
    private const val UNITS_PER_DEGREE = 1_000_000.0

    // Around a single place.
    private const val SMALLEST_SPAN = 0.01

    fun place(text: String?): Place? = numbers(text).takeIf { it.size == 2 }?.let { (latitude, longitude) -> Place(latitude, longitude) }

    fun span(text: String?): Span? = numbers(text).takeIf { it.size == 4 }?.let { Span(Place(it[0], it[1]), it[2], it[3]) }

    fun text(span: Span): String = listOf(span.center.latitude, span.center.longitude, span.latitudes, span.longitudes)
        .joinToString(" ") { (it * UNITS_PER_DEGREE).roundToLong().toString() }

    // Each piece has a place, and how far each next one is from the one before it.
    fun path(pieces: List<String>): List<Place> = pieces.flatMap { piece ->
        var latitude = 0L
        var longitude = 0L
        piece.split(' ').mapNotNull { it.toLongOrNull() }.chunked(2).filter { it.size == 2 }.map { (north, east) ->
            latitude += north
            longitude += east
            Place(latitude / UNITS_PER_DEGREE, longitude / UNITS_PER_DEGREE)
        }
    }

    // What has all of them in it.
    fun around(places: List<Place>): Span? {
        if (places.isEmpty()) {
            return null
        }

        val south = places.minOf { it.latitude }
        val north = places.maxOf { it.latitude }
        var west = places.minOf { it.longitude }
        var east = places.maxOf { it.longitude }
        if (east - west > 180) {
            // It is shorter the other way around, over the 180th meridian.
            west = places.filter { it.longitude > 0 }.minOf { it.longitude }
            east = places.filter { it.longitude <= 0 }.maxOf { it.longitude } + 360
        }
        val isOnePlace = abs(north - south) < SMALLEST_SPAN / 1000 && abs(east - west) < SMALLEST_SPAN / 1000
        val middle = (west + east) / 2
        return Span(
            Place((south + north) / 2, if (middle > 180) middle - 360 else middle),
            if (isOnePlace) SMALLEST_SPAN else north - south,
            if (isOnePlace) SMALLEST_SPAN else east - west,
        )
    }

    private fun numbers(text: String?): List<Double> = text.orEmpty().split(' ').mapNotNull { it.toDoubleOrNull() }.map { it / UNITS_PER_DEGREE }
}
