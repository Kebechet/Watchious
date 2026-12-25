package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Path
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.junit4.createComposeRule
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import org.robolectric.shadows.ShadowDialog

// The dialogs as ScreenshotTest draws the other golden files, but each watch has a picture of its own: a dialog is a window, which
// always has the size of Robolectric's screen.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], instrumentedPackages = ["androidx.wear.compose"])
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class DialogScreenshotTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun smallWatch() = looksAsRecorded("dialog", "small")

    @Test
    @Config(qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun largeWatch() = looksAsRecorded("dialog", "large")

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 1.24f)
    fun largestText() = looksAsRecorded("dialog", "largest-text")

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun dimmedScreen() = looksAsRecorded("dialog", "ambient", isAmbient = true)

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun confirmations_smallWatch() = looksAsRecorded("confirmation", "small")

    @Test
    @Config(qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun confirmations_largeWatch() = looksAsRecorded("confirmation", "large")

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 1.24f)
    fun confirmations_largestText() = looksAsRecorded("confirmation", "largest-text")

    private fun looksAsRecorded(file: String, watch: String, isAmbient: Boolean = false) {
        val tree = UiTree()
        compose.setContent {
            CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                WatchiousScreen(tree.root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }

        val screens = Golden.read(file).mapNotNull { batch ->
            compose.runOnIdle { tree.apply(batch.patches) }
            compose.waitForIdle()
            // A confirmation's text and icon appear after a moment.
            compose.mainClock.advanceTimeBy(1000)
            compose.runOnIdle { drawDialog() }
        }

        Screenshots.compare("$file-$watch", listOf(screens))
    }

    private fun drawDialog(): Bitmap? {
        val view = ShadowDialog.getLatestDialog()?.takeIf { it.isShowing }?.window?.decorView ?: return null
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(picture)
        val radius = view.width / 2f
        canvas.clipPath(Path().apply { addCircle(radius, radius, radius, Path.Direction.CW) })
        view.draw(canvas)
        return picture
    }
}
