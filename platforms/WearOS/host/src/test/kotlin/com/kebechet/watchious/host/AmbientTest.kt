package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.wear.compose.material3.ColorScheme
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// The dimmed always-on screen (https://github.com/Kebechet/Watchious/issues/125). ambient.png shows how the controls look on it.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class AmbientTest {
    @get:Rule
    val compose = createComposeRule()

    private var isAmbient by mutableStateOf(false)
    private lateinit var view: View

    @Test
    fun ambientText_isThereOnlyWhileTheScreenIsDimmed() {
        show(label("142", "AmbientText" to "--"))
        compose.onNodeWithText("142").assertIsDisplayed()

        dim(true)
        compose.onNodeWithText("--").assertIsDisplayed()
        compose.onNodeWithText("142").assertDoesNotExist()

        dim(false)
        compose.onNodeWithText("142").assertIsDisplayed()
    }

    @Test
    fun ambientText_replacesATimerToo() {
        show(node("Label", "TimerStart" to "0", "TimerEnd" to "60000", "CountsDown" to "true", "AmbientText" to "Rest"))

        dim(true)

        compose.onNodeWithText("Rest").assertIsDisplayed()
    }

    @Test
    fun privateControl_isHiddenWhileTheScreenIsDimmedAndKeepsItsPlace() {
        show(label("142 bpm", "TextColor" to "#FFFF00FF", "IsPrivate" to "true"), label("Next"))
        val bounds = compose.onNodeWithText("142 bpm").getUnclippedBoundsInRoot()
        val nextBounds = compose.onNodeWithText("Next").getUnclippedBoundsInRoot()
        assertTrue(hasYellow())

        dim(true)

        assertFalse(hasYellow())
        assertEquals(bounds, compose.onNodeWithText("142 bpm").getUnclippedBoundsInRoot())
        assertEquals(nextBounds, compose.onNodeWithText("Next").getUnclippedBoundsInRoot())

        dim(false)
        assertTrue(hasYellow())
    }

    @Test
    fun privateControl_hidesWhatIsInIt() {
        show(node("HStack", "IsPrivate" to "true").with(label("142 bpm", "TextColor" to "#FFFF00FF")))

        dim(true)

        assertFalse(hasYellow())
    }

    @Test
    fun spinner_standsStillWhileTheScreenIsDimmed() {
        compose.mainClock.autoAdvance = false
        show(node("ProgressView"))
        compose.mainClock.advanceTimeByFrame()
        val turning = draw()
        compose.mainClock.advanceTimeBy(500)
        assertFalse(draw().sameAs(turning))

        dim(true)
        compose.mainClock.advanceTimeBy(1000)
        val still = draw()
        compose.mainClock.advanceTimeBy(500)

        assertTrue(draw().sameAs(still))
    }

    @Test
    fun colors_haveBlackContainersAndDimmedTexts() {
        val scheme = ColorScheme().dimmed()

        val containers = listOf(
            scheme.primaryContainer, scheme.secondaryContainer, scheme.tertiaryContainer, scheme.errorContainer,
            scheme.surfaceContainerLow, scheme.surfaceContainer, scheme.surfaceContainerHigh, scheme.background,
        )
        containers.forEach { assertEquals(Color.Black, it) }
        listOf(scheme.primary, scheme.onSurface, scheme.onSurfaceVariant, scheme.error, scheme.onErrorContainer).forEach {
            assertTrue("$it", it.luminance() in 0.17f..0.6f)
        }
        assertTrue(scheme.onSurfaceVariant.luminance() < scheme.onSurface.luminance())
    }

    @Test
    fun darkText_isReadableOnTheBlackScreen() {
        val scheme = ColorScheme().dimmed()

        assertEquals(scheme.onSurface, Color.Black.dimmedContent(scheme))
        assertEquals(scheme.onSurface, Color(0xFF000080).dimmedContent(scheme))
        assertEquals(Color.Red.toArgb(), Color.Red.dimmedContent(scheme).toArgb())
    }

    private fun hasYellow(): Boolean {
        val picture = draw()
        val pixels = IntArray(picture.width * picture.height).also { picture.getPixels(it, 0, picture.width, 0, 0, picture.width, picture.height) }
        return pixels.any { android.graphics.Color.red(it) > 150 && android.graphics.Color.green(it) > 150 && android.graphics.Color.blue(it) < 80 }
    }

    // Not captureToImage(), which waits for a frame that never comes here.
    private fun draw(): Bitmap {
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(picture)) }
        return picture
    }

    private fun dim(isDimmed: Boolean) {
        compose.runOnIdle { isAmbient = isDimmed }
        compose.waitForIdle()
    }

    private fun show(vararg controls: UiNode) {
        val page = node("Page", "Route" to "/").with(*controls)
        val root = UiNode(0, "#root").with(node("NavigationStack").with(page))
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
        compose.waitForIdle()
    }

    private var lastId = 0

    private fun label(text: String, vararg attributes: Pair<String, String>): UiNode =
        node("Label", *attributes).with(node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private fun UiNode.with(vararg nodes: UiNode): UiNode = also { it.children.addAll(nodes) }
}
