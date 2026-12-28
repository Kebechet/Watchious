package com.kebechet.watchious.maps

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

internal class MapSpotTest {
    private val area = Area(200.0, 100.0)
    private val castle = Place(48.142, 17.1)

    @Test
    fun itsMiddleIsInTheMiddle_AndTheRestAroundIt() {
        val spot = MapSpot(castle, 15.0)

        assertPoint(100.0, 50.0, spot.toScreen(castle, area))
        val northEast = spot.toScreen(Place(48.143, 17.102), area)
        assertTrue("$northEast", northEast.x > 100 && northEast.y < 50)
        // Google's zoom levels: 256 dp for the whole world at level 0.
        assertEquals(256.0 * 32768 * 0.002 / 360, northEast.x - 100, 1e-6)
    }

    @Test
    fun aSpanIsShownWhole_AsLargeAsItCanBe() {
        val high = Span(castle, 0.01, 0.001)
        val wide = Span(castle, 0.001, 0.01)

        val ofHigh = MapSpot.of(high, area)
        val ofWide = MapSpot.of(wide, area)

        assertEquals(0.0, ofHigh.toScreen(Place(castle.latitude + 0.005, castle.longitude), area).y, 1e-6)
        assertEquals(100.0, ofHigh.toScreen(Place(castle.latitude - 0.005, castle.longitude), area).y, 1e-6)
        assertEquals(0.0, ofWide.toScreen(Place(castle.latitude, castle.longitude - 0.005), area).x, 1e-6)
        assertEquals(200.0, ofWide.toScreen(Place(castle.latitude, castle.longitude + 0.005), area).x, 1e-6)
    }

    @Test
    fun aPointAndTheWholeWorld_StayWithinTheZoomLevels() {
        assertEquals(20.0, MapSpot.of(Span(castle, 1e-9, 1e-9), area).zoom, 0.0)
        assertEquals(1.0, MapSpot.of(Span(Place(0.0, 0.0), 180.0, 360.0), area).zoom, 0.0)
        assertEquals(20.0, MapSpot(castle, 19.5).zoomed(5.0).zoom, 0.0)
        assertEquals(1.0, MapSpot(castle, 1.5).zoomed(-5.0).zoom, 0.0)
    }

    @Test
    fun itGoesAlongWithTheFinger() {
        val moved = MapSpot(castle, 15.0).moved(30.0, -20.0)

        assertPoint(130.0, 30.0, moved.toScreen(castle, area))
    }

    @Test
    fun atThePole_TheFingerMovesItNoFarther() {
        val moved = MapSpot(Place(84.0, 0.0), 2.0).moved(0.0, 100_000.0)

        assertEquals(85.05, moved.center.latitude, 0.01)
    }

    @Test
    fun whatIsUnderTheFingers_StaysThereWhileTheyZoom() {
        val spot = MapSpot(castle, 15.0)
        val under = Place(48.1425, 17.1015)
        val before = spot.toScreen(under, area)

        val after = spot.zoomed(1.5, before.x - 100, before.y - 50)

        assertEquals(16.5, after.zoom, 1e-9)
        assertPoint(before.x, before.y, after.toScreen(under, area))
    }

    @Test
    fun whatIsVisible_ShowsTheSameAgain() {
        val spot = MapSpot(castle, 15.3)

        val again = MapSpot.of(spot.visible(area), area)

        assertEquals(spot.zoom, again.zoom, 1e-6)
        assertPoint(100.0, 50.0, again.toScreen(castle, area), 1e-3)
    }

    @Test
    fun overThe180thMeridian_ItGoesTheShorterWay() {
        val spot = MapSpot(Place(0.0, 179.0), 8.0)
        val fiji = Place(0.0, -179.0)

        assertEquals(100 + 2 * 256.0 * 256 / 360, spot.toScreen(fiji, area).x, 1e-6)
        assertEquals(180.0, Math.abs(spot.towards(MapSpot(fiji, 8.0), 0.5).center.longitude), 1e-6)
        assertEquals(-179.0, spot.moved(-2 * 256.0 * 256 / 360, 0.0).center.longitude, 1e-6)
    }

    @Test
    fun aPartOfTheWay_IsBetweenBoth() {
        val from = MapSpot(castle, 14.0)
        val to = MapSpot(Place(48.142, 17.2), 16.0)

        assertEquals(MapSpot(castle, 14.0).zoom, from.towards(to, 0.0).zoom, 0.0)
        assertEquals(17.125, from.towards(to, 0.25).center.longitude, 1e-9)
        assertEquals(14.5, from.towards(to, 0.25).zoom, 1e-9)
        assertEquals(17.2, from.towards(to, 1.0).center.longitude, 1e-9)
    }

    private fun assertPoint(x: Double, y: Double, point: Point, tolerance: Double = 1e-6) {
        assertEquals("$point", x, point.x, tolerance)
        assertEquals("$point", y, point.y, tolerance)
    }
}
