package com.kebechet.watchious.host

import android.graphics.Bitmap
import androidx.compose.ui.test.assertHeightIsEqualTo
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.dp
import java.io.ByteArrayOutputStream
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// The app's images as live mode's live host gets them. The golden files' photo is a drawable of the tests, as an app has them.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class AppImagesTest {
    @get:Rule
    val compose = createComposeRule()

    @After
    fun forget() {
        AppImages.source = null
    }

    @Test
    fun theyHaveTheSizeTheyAreShownAt() {
        AppImages.source = images("drawn" to AppImage(photo(90, 60), width = 45f), "plain" to AppImage(photo(50, 40), width = null))

        show(image("drawn"), image("plain"))

        compose.onNodeWithContentDescription("drawn").assertWidthIsEqualTo(45.dp).assertHeightIsEqualTo(30.dp)
        compose.onNodeWithContentDescription("plain").assertWidthIsEqualTo(50.dp).assertHeightIsEqualTo(40.dp)
    }

    @Test
    fun theAppsImageGoesBeforeADrawableOfTheHost() {
        AppImages.source = images("golden_photo" to AppImage(photo(10, 10), width = null))

        show(image("golden_photo"))

        compose.onNodeWithContentDescription("golden_photo").assertWidthIsEqualTo(10.dp)
    }

    @Test
    fun onesThatTheAppDoesNotHaveOrThatAreNoPicturesTakeNoRoom() {
        AppImages.source = images("text" to AppImage(byteArrayOf(1, 2, 3), width = null))

        show(node("Label", text("Above")), image("missing"), image("text"), node("Label", text("Below")))

        val above = compose.onNodeWithText("Above").getUnclippedBoundsInRoot()
        val below = compose.onNodeWithText("Below").getUnclippedBoundsInRoot()
        assertEquals(0f, (below.top - above.bottom).value, 1f)
    }

    private fun images(vararg images: Pair<String, AppImage>) = AppImages(images.toMap())

    private fun photo(width: Int, height: Int): ByteArray {
        val bytes = ByteArrayOutputStream()
        Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.PNG, 100, bytes)
        return bytes.toByteArray()
    }

    private fun show(vararg content: UiNode) {
        val page = node("Page", node("VStack", *content).with("Spacing", "0")).with("Route", "/")
        val root = node("#root", node("NavigationStack", page))
        compose.setContent { WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun text(text: String) = node(UiNode.TEXT_TYPE).also { it.text = text }

    private fun image(name: String, description: String = name) = node("Image").with("Source", name).with("Description", description)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }
}
