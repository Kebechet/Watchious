package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Path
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
    fun smallWatch() = looksAsRecorded("dialog-small")

    @Test
    @Config(qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
    fun largeWatch() = looksAsRecorded("dialog-large")

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 1.24f)
    fun largestText() = looksAsRecorded("dialog-largest-text")

    private fun looksAsRecorded(name: String) {
        val tree = UiTree()
        compose.setContent {
            WatchiousScreen(tree.root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
        }

        val screens = Golden.read("dialog").mapNotNull { batch ->
            compose.runOnIdle { tree.apply(batch.patches) }
            compose.waitForIdle()
            compose.runOnIdle { drawDialog() }
        }

        Screenshots.compare(name, listOf(screens))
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
