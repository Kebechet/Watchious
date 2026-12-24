package com.kebechet.watchious.host

import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.dp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// https://github.com/Kebechet/Watchious/issues/229
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
// Else a character is one pixel wide.
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class HStackLayoutTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun shareWidth_everythingFits_eachGetsWhatItWants() {
        assertEquals(listOf(30, 50), shareWidth(listOf(30, 50), listOf(false, false), 100))
    }

    @Test
    fun shareWidth_tooLittle_theNarrowKeepTheirWidthAndTheOthersShareTheRest() {
        assertEquals(listOf(40, 20, 40), shareWidth(listOf(90, 20, 60), listOf(false, false, false), 100))
    }

    @Test
    fun shareWidth_freeSpace_goesToWhatStretches() {
        assertEquals(listOf(20, 40, 40), shareWidth(listOf(20, 10, 30), listOf(false, true, true), 100))
        assertEquals(listOf(20, 25, 55), shareWidth(listOf(20, 10, 55), listOf(false, true, true), 100))
    }

    @Test
    fun shareWidth_nothingAvailable_isNeverNegative() {
        assertEquals(listOf(0, 0), shareWidth(listOf(30, 50), listOf(true, false), 0))
        assertEquals(emptyList<Int>(), shareWidth(emptyList(), emptyList(), 100))
    }

    @Test
    fun longTexts_shareTheRowAndLeaveRoomBelow() {
        show(node("VStack", node("HStack", label("$LONG one"), label("$LONG two")), label("Below")))

        val first = bounds("$LONG one")
        val second = bounds("$LONG two")
        assertTrue("$first $second", first.right <= second.left)
        assertEquals(first.width.value, second.width.value, 12f)
        assertTrue("${bounds("Below")}", bounds("Below").bottom < 227.dp)
    }

    @Test
    fun shortTextBesideALongOne_staysInOneLine() {
        show(node("HStack", label(LONG), label("120 bpm")))

        assertTrue("${bounds("120 bpm")}", bounds("120 bpm").height < 25.dp)
        assertTrue("${bounds(LONG)}", bounds(LONG).height > 25.dp)
    }

    @Test
    fun buttons_standSideBySide() {
        show(node("HStack", button("Resume"), button("Finish")))

        val first = bounds("Resume")
        val second = bounds("Finish")
        assertTrue("$first $second", first.right <= second.left && second.right <= 227.dp && second.width > 40.dp)
    }

    @Test
    fun textFieldBesideALongText_getsHalfTheRow() {
        val field = node("TextField").also { it.attributes["Text"] = "Ada" }
        show(node("HStack", label(LONG), field))

        // Without its padding.
        assertTrue("${bounds("Ada")}", bounds("Ada").width > 60.dp && bounds(LONG).right <= bounds("Ada").left)
    }

    @Test
    fun scrollingChild_getsTheRestOfTheRow() {
        show(node("HStack", label("Side"), node("VStack", node("ScrollView", label("Row")))))

        assertTrue("${bounds("Side")} ${bounds("Row")}", bounds("Side").right <= bounds("Row").left)
    }

    private val DpRect.width get() = right - left
    private val DpRect.height get() = bottom - top

    private fun bounds(text: String): DpRect = compose.onNodeWithText(text).getUnclippedBoundsInRoot()

    private fun show(content: UiNode) {
        val page = node("Page", content)
        page.attributes["Route"] = "/"
        val root = node("#root", node("NavigationStack", page))
        compose.setContent { WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").also { it.attributes["Text"] = text }

    private companion object {
        const val LONG = "Resume the workout after the break"
    }
}
