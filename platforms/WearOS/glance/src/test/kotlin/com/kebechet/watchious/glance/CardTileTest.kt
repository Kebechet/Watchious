package com.kebechet.watchious.glance

import android.app.Application
import android.content.ComponentName
import android.content.Intent
import android.content.IntentFilter
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.view.View
import android.widget.FrameLayout
import androidx.test.core.app.ApplicationProvider
import androidx.wear.protolayout.DeviceParametersBuilders.DeviceParameters
import androidx.wear.protolayout.DeviceParametersBuilders.SCREEN_SHAPE_ROUND
import androidx.wear.protolayout.expression.VersionBuilders.VersionInfo
import androidx.wear.tiles.RequestBuilders.TileRequest
import androidx.wear.tiles.renderer.TileRenderer
import com.kebechet.watchious.host.Screenshots
import java.io.File
import java.time.Duration
import java.time.Instant
import java.time.temporal.ChronoUnit
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// With tests/glance/cards.json, which GlanceCardTests.cs records at 18:00: its first card is shown then, and the others follow, one each minute.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w240dp-h240dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
class CardTileTest {
    private val now = Instant.parse("2026-11-24T18:00:00Z")
    private val app = ApplicationProvider.getApplicationContext<Application>()
    private val json = File(System.getProperty("watchious.glance")!!, "cards.json").readText()
    private val cards = CardEntry.readAll(json)

    @Before
    fun addTheAppsActivity() {
        val activity = ComponentName(app, "MainActivity")
        shadowOf(app.packageManager).addActivityIfNotPresent(activity)
        shadowOf(app.packageManager).addIntentFilterForActivity(activity, IntentFilter(Intent.ACTION_MAIN).apply { addCategory(Intent.CATEGORY_LAUNCHER) })
    }

    // tests/screenshots/wearos/glance-cards.png: a row for each watch, a column for each card, and one without any. A view that is drawn
    // on a bitmap isn't clipped, so the containers have no round corners here.
    @Test
    fun looksAsRecorded() {
        val watches = listOf(192 to 1f, 227 to 1f, 192 to 1.24f)
        Screenshots.compare("glance-cards", watches.map { (size, fontScale) ->
            RuntimeEnvironment.setFontScale(fontScale)
            cards.indices.map { index -> drawAtOnce(size, fontScale) { listOf(it[index]) } } + drawAtOnce(size, fontScale) { emptyList() }
        })
    }

    @Test
    fun timeline_hasTheCurrentCardForNow_andEachLaterOneUntilTheNext() {
        val timeline = CardTile(app, "App", request(227, 1f), now.plusSeconds(90)).createTimeline(cards)

        val entries = timeline.timelineEntries
        assertEquals(cards.size - 1, entries.size)
        assertEquals(null, entries[0].validity)
        assertEquals(now.plusSeconds(120).toEpochMilli(), entries[1].validity!!.startMillis)
        assertEquals(now.plusSeconds(180).toEpochMilli(), entries[1].validity!!.endMillis)
        assertEquals(Long.MAX_VALUE, entries.last().validity!!.endMillis)
    }

    // The watch works out the texts that count with its own clock, which can't be set: the times move to now, and a picture that took
    // a second is drawn again.
    private fun drawAtOnce(size: Int, fontScale: Float, choose: (List<CardEntry>) -> List<CardEntry>): Bitmap {
        while (true) {
            val start = Instant.now().truncatedTo(ChronoUnit.SECONDS)
            val moved = Regex("\\d{13}").replace(json) { (it.value.toLong() + Duration.between(now, start).toMillis()).toString() }
            val picture = draw(choose(CardEntry.readAll(moved)), size, fontScale, start)
            if (Instant.now().truncatedTo(ChronoUnit.SECONDS) == start) {
                return picture
            }
        }
    }

    private fun draw(shown: List<CardEntry>, size: Int, fontScale: Float, now: Instant): Bitmap {
        val request = request(size, fontScale)
        val layout = CardTile(app, "Steps & more", request, now).createTimeline(shown).timelineEntries.last().layout!!
        val parent = FrameLayout(app)
        TileRenderer(app, Runnable::run) {}.inflateAsync(layout, request.scope.collectResources(), parent).get()
        shadowOf(app.mainLooper).idle()
        val pixels = size * 2
        val exactly = View.MeasureSpec.makeMeasureSpec(pixels, View.MeasureSpec.EXACTLY)
        parent.measure(exactly, exactly)
        parent.layout(0, 0, pixels, pixels)
        return Bitmap.createBitmap(pixels, pixels, Bitmap.Config.ARGB_8888).also {
            it.eraseColor(Color.BLACK)
            parent.draw(Canvas(it))
        }
    }

    private fun request(size: Int, fontScale: Float) = TileRequest.Builder()
        .setDeviceConfiguration(
            DeviceParameters.Builder()
                .setScreenWidthDp(size).setScreenHeightDp(size).setScreenDensity(2f).setFontScale(fontScale).setScreenShape(SCREEN_SHAPE_ROUND)
                .setRendererSchemaVersion(VersionInfo.Builder().setMajor(1).setMinor(600).build())
                .build()
        )
        .build()
}
