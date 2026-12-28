package com.kebechet.watchious.maps

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

// What C# writes, and reads again (MapText.cs).
internal class MapTextTest {
    @Test
    fun placesAndSpans_AreMillionthsOfADegree() {
        assertEquals(Place(48.1435, -17.1077), MapText.place("48143500 -17107700"))
        assertEquals(Span(Place(48.1435, -17.1077), 0.009, 0.0135), MapText.span("48143500 -17107700 9000 13500"))
        assertEquals("48143500 -17107700 9000 13500", MapText.text(Span(Place(48.1435, -17.1077), 0.009, 0.0135)))
        assertNull(MapText.place(null))
        assertNull(MapText.span("48143500 17107700"))
    }

    @Test
    fun eachPieceOfAPath_StartsWithAPlace() {
        val path = MapText.path(listOf("48000000 17000000 100 -200 100 0", "48000300 17000100"))

        assertEquals(listOf(Place(48.0, 17.0), Place(48.0001, 16.9998), Place(48.0002, 16.9998), Place(48.0003, 17.0001)), path)
        assertEquals(emptyList<Place>(), MapText.path(emptyList()))
    }

    @Test
    fun aroundPlaces_IsWhatHasAllOfThem() {
        assertSpan(48.5, 17.0, 1.0, 2.0, MapText.around(listOf(Place(48.0, 16.0), Place(49.0, 18.0), Place(48.7, 17.0))))
        assertSpan(48.0, 16.0, 0.01, 0.01, MapText.around(listOf(Place(48.0, 16.0))))
        assertSpan(0.0, 180.0, 0.0, 2.0, MapText.around(listOf(Place(0.0, 179.0), Place(0.0, -179.0))))
        assertSpan(0.0, -179.0, 0.0, 4.0, MapText.around(listOf(Place(0.0, 179.0), Place(0.0, -177.0))))
        assertNull(MapText.around(emptyList()))
    }

    private fun assertSpan(latitude: Double, longitude: Double, latitudes: Double, longitudes: Double, span: Span?) {
        val actual = listOf(span!!.center.latitude, span.center.longitude, span.latitudes, span.longitudes)
        listOf(latitude, longitude, latitudes, longitudes).zip(actual).forEach { (expected, value) -> assertEquals("$span", expected, value, 1e-9) }
    }
}
