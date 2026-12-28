package com.kebechet.watchious.maps

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableDoubleStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.setValue
import kotlin.math.max

// Shows some streets around the user.
private const val FOLLOWING_ZOOM = 16.0

// What the map shows.
internal enum class Goal {
    // All of the pins and lines.
    EVERYTHING,

    // The Region of C#.
    REGION,

    // Wherever the user goes.
    USER,

    // Where it is, such as after the user has moved it.
    HERE,
}

// Decides what the map shows, and what C# hears of it.
internal class MapCamera {
    var goal by mutableStateOf(Goal.EVERYTHING)
        private set

    // Null before there is anything to show.
    var spot by mutableStateOf<MapSpot?>(null)

    // The app doesn't move the map under the user's finger.
    var isHeld by mutableStateOf(false)

    // How close the user has zoomed in while the map follows them. It stays so.
    private var followingZoom by mutableDoubleStateOf(FOLLOWING_ZOOM)

    // What the user moved the map to, and C# hasn't sent back yet.
    private var reportedRegions = listOf<String>()
    private var region: String? = null
    private var isFollowing = false
    private var isNew = true

    fun update(newRegion: String?, isFollowingNow: Boolean) {
        val place = reportedRegions.indexOf(newRegion)
        val isOtherRegion = newRegion != region && place < 0
        if (newRegion != region && place >= 0) {
            reportedRegions = reportedRegions.drop(place + 1)
        }

        when {
            isFollowingNow && (isNew || !isFollowing) -> {
                goal = Goal.USER
                followingZoom = FOLLOWING_ZOOM
            }
            isFollowingNow -> {}
            isNew || isOtherRegion -> goal = if (newRegion == null) Goal.EVERYTHING else Goal.REGION
            // The app has ended it.
            isFollowing && goal == Goal.USER -> goal = Goal.HERE
        }
        region = newRegion
        isFollowing = isFollowingNow
        isNew = false
    }

    // Where the map should go now, if anywhere. The pins need more room above, since each one stands on its place.
    fun target(area: Area, places: List<Place>, user: Place?, roomForPins: Double = 0.0): MapSpot? = when (goal) {
        Goal.REGION -> MapText.span(region)?.let { MapSpot.of(it, area) }
        Goal.EVERYTHING -> MapText.around(places)?.let { MapSpot.of(it, area.copy(height = max(area.height - roomForPins, 1.0))).moved(0.0, roomForPins / 2) }
            ?: user?.let { MapSpot.of(MapText.around(listOf(it))!!, area) }
        Goal.USER -> user?.let { MapSpot(it, followingZoom) }
        Goal.HERE -> null
    }

    fun move(right: Double, down: Double, dispatch: (event: String, value: String?) -> Unit) {
        spot = spot?.moved(right, down) ?: return
        if (goal == Goal.USER) {
            dispatch("followingended", null)
        }
        goal = Goal.HERE
    }

    // Around the point, from the middle of the map. A map that follows the user goes on with it, and keeps them in the middle.
    fun zoom(levels: Double, right: Double = 0.0, down: Double = 0.0) {
        if (goal == Goal.USER) {
            spot = spot?.zoomed(levels)
            followingZoom = spot?.zoom ?: followingZoom
        } else {
            spot = spot?.zoomed(levels, right, down) ?: return
            goal = Goal.HERE
        }
    }

    // After the user has moved the map or zoomed.
    fun report(area: Area, dispatch: (event: String, value: String?) -> Unit) {
        val text = MapText.text(spot?.visible(area) ?: return)
        reportedRegions = reportedRegions.takeLast(9) + text
        dispatch("regionchanged", text)
    }

    companion object {
        // While another page is on top of the map's.
        val Saver: Saver<MapCamera, Any> = listSaver(
            save = {
                val spot = it.spot
                listOf(it.goal.name, spot?.center?.latitude, spot?.center?.longitude, spot?.zoom, it.followingZoom, it.region, it.isFollowing) + it.reportedRegions
            },
            restore = { saved ->
                MapCamera().apply {
                    goal = Goal.valueOf(saved[0] as String)
                    spot = (saved[1] as Double?)?.let { MapSpot(Place(it, saved[2] as Double), saved[3] as Double) }
                    followingZoom = saved[4] as Double
                    region = saved[5] as String?
                    isFollowing = saved[6] as Boolean
                    reportedRegions = saved.drop(7).map { it as String }
                    isNew = false
                }
            },
        )
    }
}
