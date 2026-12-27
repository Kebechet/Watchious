package com.kebechet.watchious.host

import android.app.Activity
import android.content.res.Configuration
import android.graphics.Bitmap
import android.graphics.Canvas
import android.os.SystemClock
import android.view.View
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.FontScale
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.RoundScreen
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.then
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import java.time.Instant
import java.util.TimeZone
import org.junit.After
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.ParameterizedRobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Draws each golden file on a small watch, on a large one and with the largest text, and compares it with the picture in
// tests/screenshots/wearos: a row for each watch, a column for each batch.
@RunWith(ParameterizedRobolectricTestRunner::class)
@Config(
    sdk = [36],
    // Room for the largest watch below.
    qualifiers = "w240dp-h240dp-small-notlong-round-watch-xhdpi-keyshidden-nonav",
    // The time at the top of the screen then comes from Robolectric's clock.
    instrumentedPackages = ["androidx.wear.compose"],
)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class ScreenshotTest(private val name: String) {
    @get:Rule
    val compose = createComposeRule()

    private val timeZone = TimeZone.getDefault()

    @Before
    fun setTheClock() {
        TimeZone.setDefault(TimeZone.getTimeZone("UTC"))
        SystemClock.setCurrentTimeMillis(TEN_PAST_TEN)
        registerMeter()
        useSampleFonts()
    }

    @After
    fun resetTimeZone() {
        TimeZone.setDefault(timeZone)
    }

    @Test
    fun looksAsRecorded() {
        var tree by mutableStateOf(UiTree())
        var watch by mutableStateOf(WATCHES.first())
        lateinit var view: View
        compose.setContent {
            view = LocalView.current
            key(tree) {
                DeviceConfigurationOverride(
                    DeviceConfigurationOverride.ForcedSize(DpSize(watch.size.dp, watch.size.dp)) then
                        DeviceConfigurationOverride.FontScale(watch.fontScale) then
                        DeviceConfigurationOverride.RoundScreen(true) then
                        configurationOfSize(watch.size),
                ) {
                    Box(Modifier.clip(CircleShape).background(Color.Black)) {
                        CompositionLocalProvider(
                            LocalClock provides { NOW },
                            LocalIsAmbient provides (name == "ambient"),
                            LocalSystemInput provides SystemInput(view.context as Activity),
                        ) {
                            WatchiousScreen(tree.root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
                        }
                    }
                }
            }
        }

        val batches = Golden.read(name)
        val screens = WATCHES.map { next ->
            val nextTree = UiTree()
            compose.runOnIdle {
                watch = next
                tree = nextTree
            }
            batches.map { batch ->
                compose.runOnIdle { nextTree.apply(batch.patches) }
                compose.waitForIdle()
                val pixels = next.size * PIXELS_PER_DP
                // Not captureToImage(), which waits for a frame that never comes here.
                Bitmap.createBitmap(pixels, pixels, Bitmap.Config.ARGB_8888).also { compose.runOnIdle { view.draw(Canvas(it)) } }
            }
        }

        Screenshots.compare(name, screens)
    }

    // ForcedSize doesn't change the configuration, which Material and RoundScreen.kt take the screen's size from.
    private fun configurationOfSize(size: Int) = DeviceConfigurationOverride { content ->
        val configuration = Configuration(LocalConfiguration.current).apply {
            screenWidthDp = size
            screenHeightDp = size
        }
        CompositionLocalProvider(LocalConfiguration provides configuration, content = content)
    }

    private class Watch(val size: Int, val fontScale: Float)

    companion object {
        private const val TEN_PAST_TEN = (10 * 60 + 10) * 60_000L
        private const val PIXELS_PER_DP = 2

        // For the texts that update themselves (GoldenTimersPage.razor).
        private val NOW = Instant.parse("2026-11-24T18:00:00Z").toEpochMilli()

        // The smallest and the largest common screen, and the largest text of Wear OS' settings.
        private val WATCHES = listOf(Watch(192, 1f), Watch(227, 1f), Watch(192, 1.24f))

        // Not about what a control looks like here: they show what other files show too, or only watchOS draws them. And the dialogs,
        // which DialogScreenshotTest draws.
        private val WITHOUT_PICTURE = setOf("back", "confirmation", "dialog", "every-view", "failed-batch", "navigation", "refused-batches", "watchious-texts")

        @JvmStatic
        @ParameterizedRobolectricTestRunner.Parameters(name = "{0}")
        fun names(): List<String> = Golden.names - WITHOUT_PICTURE
    }
}
