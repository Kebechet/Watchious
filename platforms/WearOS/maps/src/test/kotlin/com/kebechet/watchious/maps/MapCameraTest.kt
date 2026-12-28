package com.kebechet.watchious.maps

import androidx.compose.runtime.saveable.SaverScope
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

internal class MapCameraTest {
    private val area = Area(200.0, 200.0)
    private val castle = Place(48.142, 17.1)
    private val river = Place(48.138, 17.109)
    private val events = mutableListOf<Pair<String, String?>>()
    private val camera = MapCamera()

    @Test
    fun withoutARegion_ItShowsEverything_OrTheUserAlone() {
        camera.update(null, false)

        assertEquals(Goal.EVERYTHING, camera.goal)
        assertEquals(MapSpot.of(MapText.around(listOf(castle, river))!!, area), camera.target(area, listOf(castle, river), null))
        assertEquals(MapSpot.of(MapText.around(listOf(river))!!, area), camera.target(area, emptyList(), river))
        assertNull(camera.target(area, emptyList(), null))
    }

    @Test
    fun pins_GetMoreRoomAbove() {
        camera.update(null, false)

        val south = Place(48.13, 17.101)
        val target = camera.target(area, listOf(castle, south), null, roomForPins = 20.0)!!

        // The middle of a span is that of its degrees, which the map stretches a little more towards the pole.
        assertEquals(20.0, target.toScreen(castle, area).y, 0.1)
        assertEquals(200.0, target.toScreen(south, area).y, 0.1)
        assertEquals(200.0, target.toScreen(castle, area).x + target.toScreen(south, area).x, 1e-6)
    }

    @Test
    fun followingGoesBeforeTheRegion_AndStopsWhereItIs() {
        camera.update(REGION, true)
        val whileFollowing = camera.target(area, listOf(castle), river)
        val beforeTheFirstPosition = camera.target(area, listOf(castle), null)
        camera.update(REGION, false)

        assertEquals(MapSpot(river, 16.0), whileFollowing)
        assertNull(beforeTheFirstPosition)
        assertEquals(Goal.HERE, camera.goal)
        assertNull(camera.target(area, listOf(castle), river))
    }

    @Test
    fun followingAgain_ShowsTheUserFromTheUsualHeight() {
        camera.update(null, true)
        camera.spot = MapSpot(river, 16.0)
        camera.zoom(2.0)
        val zoomed = camera.target(area, emptyList(), river)
        camera.update(null, false)
        camera.update(null, true)

        assertEquals(MapSpot(river, 18.0), zoomed)
        assertEquals(MapSpot(river, 16.0), camera.target(area, emptyList(), river))
        assertEquals(emptyList<Any>(), events)
    }

    @Test
    fun aFingerThatMovesTheMap_EndsFollowingOnce() {
        camera.update(null, true)
        camera.spot = MapSpot(river, 16.0)

        camera.move(10.0, 0.0, ::hear)
        camera.move(10.0, 0.0, ::hear)

        assertEquals(listOf("followingended" to null), events)
        assertEquals(Goal.HERE, camera.goal)
        assertEquals(MapSpot(river, 16.0).moved(20.0, 0.0).center.longitude, camera.spot!!.center.longitude, 1e-9)
    }

    @Test
    fun beforeThereIsAnythingToShow_TheFingerDoesNothing() {
        camera.update(null, false)

        camera.move(10.0, 0.0, ::hear)
        camera.zoom(1.0)
        camera.report(area, ::hear)

        assertEquals(Goal.EVERYTHING, camera.goal)
        assertEquals(emptyList<Any>(), events)
    }

    @Test
    fun regionsThatItReported_ComeBackWithoutMovingIt() {
        camera.update(null, false)
        camera.spot = MapSpot(river, 16.0)
        repeat(3) {
            camera.move(10.0, 0.0, ::hear)
            camera.report(area, ::hear)
        }
        val regions = events.map { it.second!! }

        val goals = regions.map {
            camera.update(it, false)
            camera.goal
        }
        camera.update(regions[0], false)

        assertEquals(List(3) { Goal.HERE }, goals)
        // Not the one that it last reported: the app wants it back.
        assertEquals(Goal.REGION, camera.goal)
        assertEquals(MapSpot.of(MapText.span(regions[0])!!, area), camera.target(area, emptyList(), null))
    }

    @Test
    fun aRegionFromTheApp_MovesAMapThatTheUserMoved() {
        camera.update(null, false)
        camera.spot = MapSpot(river, 16.0)
        camera.move(10.0, 0.0, ::hear)

        camera.update(REGION, false)
        val afterTheRegion = camera.goal
        camera.zoom(1.0)
        camera.update(REGION, false)
        val afterZooming = camera.goal
        camera.update(null, false)

        assertEquals(Goal.REGION, afterTheRegion)
        assertEquals(Goal.HERE, afterZooming)
        assertEquals(Goal.EVERYTHING, camera.goal)
    }

    @Test
    fun aMapThatComesBack_ShowsTheSame() {
        camera.update(REGION, true)
        camera.spot = MapSpot(river, 16.0)
        camera.zoom(1.0)
        camera.report(area, ::hear)

        val saved = with(MapCamera.Saver) { SaverScope { true }.save(camera) }!!
        val restored = MapCamera.Saver.restore(saved)!!
        restored.update(REGION, true)
        val target = restored.target(area, emptyList(), river)
        restored.update(events.single().second, false)

        assertEquals(17.0, restored.spot!!.zoom, 0.0)
        assertEquals(river.longitude, restored.spot!!.center.longitude, 1e-9)
        assertEquals(MapSpot(river, 17.0), target)
        assertEquals(Goal.HERE, restored.goal)
    }

    private fun hear(event: String, value: String?) {
        events += event to value
    }

    private companion object {
        const val REGION = "48138800 17104800 2698 4043"
    }
}
