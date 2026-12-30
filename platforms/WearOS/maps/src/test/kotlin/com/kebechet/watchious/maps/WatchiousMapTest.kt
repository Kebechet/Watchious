package com.kebechet.watchious.maps

import android.Manifest
import android.app.Application
import android.graphics.Bitmap
import android.graphics.Canvas
import android.location.Location
import android.location.LocationManager
import android.os.SystemClock
import android.view.View
import androidx.activity.ComponentActivity
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.TouchInjectionScope
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.click
import androidx.compose.ui.test.doubleClick
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.onAllNodesWithContentDescription
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.pinch
import androidx.compose.ui.test.swipe
import androidx.compose.ui.test.swipeWithVelocity
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.test.core.app.ApplicationProvider
import com.kebechet.watchious.host.Screenshots
import com.kebechet.watchious.host.WatchiousComposeHost
import com.kebechet.watchious.host.WatchiousEventListener
import java.io.File
import java.util.Base64
import java.util.TimeZone
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// The map as an app has it: the steps of GoldenMapPage.razor in the host, without a key for Google's streets.
@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(
    sdk = [36],
    qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav",
    // The time at the top of the screen then comes from Robolectric's clock.
    instrumentedPackages = ["androidx.wear.compose"],
)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class WatchiousMapTest {
    @get:Rule
    val compose = createAndroidComposeRule<ComponentActivity>()

    private val batches = File(System.getProperty("watchious.maps")!!, "map.golden").readLines()
        .filter { it.startsWith("> ") }.map { Base64.getDecoder().decode(it.drop(2)) }
    private val events = mutableListOf<Pair<String, String?>>()
    private val application = ApplicationProvider.getApplicationContext<Application>()
    private val locations = application.getSystemService(LocationManager::class.java)
    private val timeZone = TimeZone.getDefault()
    private lateinit var host: WatchiousComposeHost

    @Before
    fun registerTheMap() {
        TimeZone.setDefault(TimeZone.getTimeZone("UTC"))
        SystemClock.setCurrentTimeMillis(TEN_PAST_TEN)
        if (!isRegistered) {
            MapViewsInitializer().create(application)
            isRegistered = true
        }
        shadowOf(application).grantPermissions(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION)
        shadowOf(locations).setProviderEnabled(LocationManager.GPS_PROVIDER, true)
    }

    @After
    fun resetTimeZone() {
        TimeZone.setDefault(timeZone)
    }

    @Test
    fun itLooksAsRecorded() {
        moveUser(RIVER)

        val pictures = batches.map { batch ->
            show(batch)
            draw()
        }
        compose.runOnUiThread { host.setAmbient(true) }
        // The dimmed map is of step 4, which has the user too.
        val dimmed = show(steps = 4, isAmbient = true).let { draw() }

        Screenshots.compare("map", listOf(pictures, listOf(dimmed)))
    }

    @Test
    fun aTapOnAPin_ReachesTheApp_AndShowsItsLabel() {
        show(steps = 1)

        pin("Car").performClick()

        assertEquals(listOf("Native.clicked" to null), events)
        compose.onAllNodesWithText("Car").assertCountEquals(1)

        compose.onRoot().performTouchInput { click(Offset(centerX, 60.dp.toPx())) }
        compose.mainClock.advanceTimeBy(1000)

        compose.onAllNodesWithText("Car").assertCountEquals(0)
    }

    @Test
    fun aFinger_MovesTheMap_AndTheAppHearsWhereItIs() {
        show(steps = 2)
        val before = pin("Car").tip()

        drag(Offset(40f, -20f))

        val after = pin("Car").tip()
        assertEquals(20f, after.x - before.x, 1f)
        assertEquals(-10f, after.y - before.y, 1f)
        val (event, region) = events.single()
        assertEquals("Native.regionchanged", event)
        val center = MapText.span(region)!!.center
        assertTrue("$center", center.longitude in 17.1035..17.1047 && center.latitude in 48.1380..48.1388)
    }

    @Test
    fun aFastFinger_ThrowsTheMap() {
        show(steps = 2)
        val before = pin("Car").tip()

        compose.onRoot().performTouchInput { swipeWithVelocity(center, center + Offset(60.dp.toPx(), 0f), endVelocity = 1500f) }
        compose.waitForIdle()

        val way = pin("Car").tip().x - before.x
        assertTrue("$way", way > 90)
        assertEquals(listOf("Native.regionchanged"), events.map { it.first })
    }

    @Test
    fun movingTheMap_EndsFollowingTheUser() {
        moveUser(RIVER)
        show(steps = 3)
        val before = pin("Car").tip()
        moveUser(Place(RIVER.latitude, RIVER.longitude + 0.001))
        val afterTheirStep = pin("Car").tip()

        drag(Offset(40f, 0f))
        moveUser(Place(RIVER.latitude, RIVER.longitude + 0.002))

        // 256 dp for the whole world at Google's zoom level 0, and twice as much at each next one.
        assertEquals(-256f * 65536 * 0.001f / 360, afterTheirStep.x - before.x, 1f)
        assertEquals(20f, pin("Car").tip().x - afterTheirStep.x, 1f)
        assertEquals(listOf("Native.followingended", "Native.regionchanged"), events.map { it.first })
    }

    @Test
    fun theCrown_ZoomsAroundTheUser_WhileTheMapFollowsThem() {
        moveUser(RIVER)
        show(steps = 3)
        val before = pin("Car").tip()

        turnCrown(200f)

        val after = pin("Car").tip()
        assertEquals(2 * (before.x - 113.5f), after.x - 113.5f, 1f)
        assertEquals(2 * (before.y - 113.5f), after.y - 113.5f, 1f)
        assertEquals(listOf("Native.regionchanged"), events.map { it.first })
    }

    @Test
    fun twoFingers_ZoomAroundWhatIsBetweenThem() {
        show(steps = 2)
        val before = pin("Start").tip().distanceTo(pin("Car").tip())

        compose.onRoot().performTouchInput {
            pinch(center - Offset(20f, 0f), center - Offset(80f, 0f), center + Offset(20f, 0f), center + Offset(80f, 0f))
        }
        compose.waitForIdle()

        val after = pin("Start").tip().distanceTo(pin("Car").tip())
        // The fingers are four times as far from each other in the end, and the map begins to follow them a little later.
        assertTrue("$before $after", after / before in 1.8f..4f)
        assertEquals(113.5f, pin("Car").tip().x, 2f)
        assertEquals(listOf("Native.regionchanged"), events.map { it.first })
    }

    @Test
    fun twoFingersThatDrift_KeepTheMapWithTheUser() {
        moveUser(RIVER)
        show(steps = 3)

        compose.onRoot().performTouchInput {
            pinch(center - Offset(20f, 0f), center - Offset(40f, 0f), center + Offset(20f, 0f), center + Offset(120f, 0f))
        }
        moveUser(Place(RIVER.latitude, RIVER.longitude + 0.001))

        assertEquals(listOf("Native.regionchanged"), events.map { it.first })
        val center = MapText.span(events.single().second)!!.center
        assertEquals(RIVER.longitude, center.longitude, 1e-5)
    }

    @Test
    fun theMapWaits_WhileAFingerIsOnIt() {
        moveUser(RIVER)
        show(steps = 3)
        val before = pin("Car").tip()

        compose.onRoot().performTouchInput { down(Offset(centerX + 40.dp.toPx(), centerY)) }
        moveUser(Place(RIVER.latitude, RIVER.longitude + 0.001))
        val whileHeld = pin("Car").tip()
        compose.onRoot().performTouchInput { up() }
        compose.waitForIdle()

        assertEquals(before, whileHeld)
        assertEquals(-256f * 65536 * 0.001f / 360, pin("Car").tip().x - before.x, 1f)
        assertEquals(emptyList<Any>(), events)
    }

    @Test
    fun aDoubleTap_ZoomsInOnce() {
        show(steps = 2)
        val before = pin("Start").tip().distanceTo(pin("Car").tip())

        compose.onRoot().performTouchInput { doubleClick(Offset(centerX, centerY + 40.dp.toPx())) }
        compose.waitForIdle()

        assertEquals(2f, pin("Start").tip().distanceTo(pin("Car").tip()) / before, 0.05f)
        assertEquals(listOf("Native.regionchanged"), events.map { it.first })
    }

    @Test
    fun aSwipeFromTheLeftEdge_IsNotForTheMap() {
        show(steps = 2)
        val before = pin("Car").tip()

        compose.onRoot().performTouchInput { swipe(Offset(10.dp.toPx(), centerY), Offset(60.dp.toPx(), centerY), durationMillis = 400) }
        compose.waitForIdle()

        assertEquals(before, pin("Car").tip())
        assertEquals(emptyList<Any>(), events)
    }

    @Test
    @Config(qualifiers = "+ar-ldrtl")
    fun fromRightToLeft_TheWestIsStillOnTheLeft() {
        show(steps = 1)
        val (start, car) = pin("Start").tip() to pin("Car").tip()

        pin("Start").performClick()

        assertEquals(View.LAYOUT_DIRECTION_RTL, compose.activity.resources.configuration.layoutDirection)
        assertTrue("$start $car", start.x < car.x)
        assertEquals(227f, start.x + car.x, 1f)
        val label = compose.onNodeWithText("Start").getUnclippedBoundsInRoot()
        assertEquals(start.x, (label.left + label.right).value / 2, 1f)
    }

    @Test
    fun aDisabledMap_StaysAsItIs() {
        show(steps = 5)
        val before = pin("Car").tip()

        drag(Offset(40f, 40f))
        turnCrown(200f)

        assertEquals(before, pin("Car").tip())
        assertEquals(emptyList<Any>(), events)
        pin("Car").assertIsNotEnabled()
    }

    @Test
    fun aMapThatMayNotBeMovedOrZoomed_StillHasItsPins() {
        show(steps = 6)
        val before = pin("Car").tip()

        drag(Offset(0f, 40f))
        turnCrown(200f)
        compose.onRoot().performTouchInput { doubleClick(Offset(centerX, centerY)) }
        compose.waitForIdle()
        pin("Car").performClick()

        assertEquals(before, pin("Car").tip())
        assertEquals(listOf("Native.clicked"), events.map { it.first })
    }

    @Test
    fun theUserIsLookedFor_OnlyWhileTheMapShowsThem() {
        show(steps = 2)
        val before = shadowOf(locations).getRequestLocationUpdateListeners().size
        show(batches[2])
        val whileFollowing = shadowOf(locations).getRequestLocationUpdateListeners().size
        show(batches[3])
        show(batches[4])

        assertEquals(0, before)
        assertEquals(1, whileFollowing)
        assertEquals(0, shadowOf(locations).getRequestLocationUpdateListeners().size)
    }

    private fun show(steps: Int, isAmbient: Boolean = false) {
        start()
        host.setAmbient(isAmbient)
        batches.take(steps).forEach { show(it) }
        events.clear()
    }

    private fun show(batch: ByteArray) {
        if (!::host.isInitialized) {
            start()
        }
        host.render(batch)
        compose.waitForIdle()
    }

    // Before the activity is on the screen, as in an app.
    private fun start() = compose.activityRule.scenario.moveToState(Lifecycle.State.CREATED).onActivity { activity ->
        host = WatchiousComposeHost(activity)
        host.setEventListener(object : WatchiousEventListener {
            override fun onEvent(eventHandlerId: Long, eventName: String, value: String?) {
                events += eventName to value
            }

            override fun onPatchesApplied() {}

            override fun onPatchesFailed(error: String) = throw AssertionError(error)
        })
        activity.setContentView(host.view)
    }.moveToState(Lifecycle.State.RESUMED)

    private fun draw(): Bitmap {
        val view = host.view
        return Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888).also { compose.runOnUiThread { view.draw(Canvas(it)) } }
    }

    private fun moveUser(place: Place) {
        compose.runOnUiThread {
            shadowOf(locations).simulateLocation(Location(LocationManager.GPS_PROVIDER).apply {
                latitude = place.latitude
                longitude = place.longitude
                accuracy = 5f
                time = SystemClock.uptimeMillis()
                elapsedRealtimeNanos = SystemClock.elapsedRealtimeNanos()
            })
        }
        compose.waitForIdle()
    }

    private fun pin(label: String) = compose.onNodeWithContentDescription(label)

    // In dp. A pin's target has its tip 7 dp above its lower edge.
    private fun SemanticsNodeInteraction.tip(): Offset {
        val bounds: DpRect = getUnclippedBoundsInRoot()
        return Offset((bounds.left + bounds.right).value / 2, bounds.bottom.value - 7)
    }

    private fun Offset.distanceTo(other: Offset) = (this - other).getDistance()

    // In pixels, and slowly enough that the map stops with the finger.
    private fun drag(way: Offset) {
        compose.onRoot().performTouchInput { dragAndRest(way) }
        compose.waitForIdle()
    }

    private fun TouchInjectionScope.dragAndRest(way: Offset) {
        // The map goes along from the first step that is longer than what a tap may move.
        assertTrue(way.getDistance() > viewConfiguration.touchSlop)
        // Beside the pins.
        down(Offset(centerX + 40.dp.toPx(), centerY - 50.dp.toPx()))
        moveBy(way)
        // There and back, so that it is fast without changing the way.
        repeat(4) { moveBy(Offset(way.x / 4, 0f), delayMillis = 10) }
        repeat(4) { moveBy(Offset(-way.x / 4, 0f), delayMillis = 10) }
        advanceEventTime(300)
        up()
    }

    private fun turnCrown(pixels: Float) {
        compose.onRoot().performRotaryScrollInput { rotateToScrollVertically(pixels) }
        compose.mainClock.advanceTimeBy(1000)
        compose.waitForIdle()
    }

    private companion object {
        const val TEN_PAST_TEN = (10 * 60 + 10) * 60_000L
        val RIVER = Place(48.138, 17.109)

        // The views stay registered from one test to the next.
        var isRegistered = false
    }
}
