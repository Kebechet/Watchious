package com.kebechet.watchious.host

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.width
import java.io.File
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// The app's own fonts. Bebas Neue's letters are much narrower than those of the watch's font, which tells them apart.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class AppFontsTest {
    @get:Rule
    val compose = createComposeRule()

    @get:Rule
    val folder = TemporaryFolder()

    private var textScale by mutableStateOf(1f)

    @Before
    fun setFonts() {
        useSampleFonts()
    }

    @After
    fun forgetFonts() {
        AppFonts.files = null
    }

    @Test
    fun aTextIsDrawnInTheFontThatItNames() {
        show(label("Watch"), label("Match", "Bebas"), label("Catch", "BebasNeue-Regular"))

        assertTrue(width("Match") < 0.8f * width("Watch"))
        assertTrue(width("Catch") < 0.8f * width("Watch"))
    }

    @Test
    fun itGrowsWithTheTextSizeOfTheWatch() {
        show(label("Match", "Bebas"))
        val normal = width("Match")

        textScale = 1.24f

        assertEquals(1.24f, width("Match") / normal, 0.05f)
    }

    @Test
    fun aFontThatIsMissingOrBrokenIsTheWatchsOwn() {
        val broken = folder.newFile("broken.ttf").apply { writeBytes(byteArrayOf(1, 2, 3)) }
        AppFonts.files = mapOf("Broken.ttf" to broken, "Gone.ttf" to File(folder.root, "gone.ttf"))
        val names = listOf(null, "Unknown", "Broken", "Gone", "Missing")

        show(*names.map { label("Match", it) }.toTypedArray())

        val labels = compose.onAllNodesWithText("Match")
        val widths = names.indices.map { labels[it].getUnclippedBoundsInRoot().width }
        assertEquals(1, widths.distinct().size)
    }

    private fun label(text: String, font: String? = null): UiNode {
        val label = node("Label", text(text)).with("HorizontalOptions", "Center")
        return if (font == null) label else label.with("FontFamily", font)
    }

    private fun width(text: String): Float = compose.onNodeWithText(text).getUnclippedBoundsInRoot().width.value

    private fun show(vararg content: UiNode) {
        val page = node("Page", node("VStack", *content)).with("Route", "/")
        val stack = node("NavigationStack", page)
            .with("Fonts", "Bebas=BebasNeue-Regular.ttf\nBebasNeue-Regular=BebasNeue-Regular.ttf\nBroken=Broken.ttf\nGone=Gone.ttf\nMissing=Missing.ttf")
        val root = node("#root", stack)
        compose.setContent {
            CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density, textScale)) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun text(text: String) = node(UiNode.TEXT_TYPE).also { it.text = text }

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }
}
