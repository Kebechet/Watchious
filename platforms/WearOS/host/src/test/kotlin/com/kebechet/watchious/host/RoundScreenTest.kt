package com.kebechet.watchious.host

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.hasScrollAction
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.LocalReduceMotion
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import kotlin.math.abs
import kotlin.math.hypot

private const val LARGE = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav"
private const val SMALL = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav"
private const val SQUARE = "w180dp-h180dp-small-notlong-notround-watch-xhdpi-keyshidden-nonav"

// https://github.com/Kebechet/Watchious/issues/111
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = LARGE)
// Else a character is one pixel wide.
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class RoundScreenTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    @Config(qualifiers = SMALL)
    fun tallPage_keepsItsButtonsOnASmallScreen() = checkTallPage(label("Middle"))

    @Test
    fun tallPage_keepsItsButtonsOnALargeScreen() = checkTallPage(button("Middle"))

    @Test
    @Config(qualifiers = SMALL)
    fun buttonsAtTheTopAndBottom_stayOnASmallScreen() = checkButtonsAtTheEdges()

    @Test
    fun buttonsAtTheTopAndBottom_stayOnALargeScreen() = checkButtonsAtTheEdges()

    @Test
    fun rowsOfTextThatFillAPage_stayOnTheScreen() {
        val texts = (1..6).map { "Row $it of a page with long text" }
        show(node("VStack", *texts.map { label(it) }.toTypedArray()))

        texts.forEach { assertOnScreen(it, corner = 4f) }
    }

    @Test
    fun rowInTheMiddle_keepsTheWholeWidth() {
        show(node("VStack", button("Only")))

        assertEquals(227f - 2 * 12f, bounds("Only").width, 1f)
    }

    @Test
    fun rowThatGetsMoreSpace_getsWiderAgain() {
        val rows = node("VStack", button("First"), button("Middle"), button("Last"))
        show(rows)
        val narrow = bounds("First").width

        compose.runOnIdle { rows.children.removeAt(2) }
        compose.waitForIdle()

        assertTrue("$narrow ${bounds("First")}", bounds("First").width > narrow)
        assertOnScreen("First")
    }

    @Test
    @Config(qualifiers = SMALL)
    fun list_keepsItsFirstAndLastRowOnASmallScreen() = checkScrolling("List")

    @Test
    fun list_keepsItsFirstAndLastRowOnALargeScreen() = checkScrolling("List")

    @Test
    fun rowsOfAList_areSmallerAtTheEdges() {
        show(node("List", *(1..12).map { button("Row $it") }.toTypedArray()))

        compose.onNode(hasScrollAction()).performTouchInput { swipeUp() }

        compose.waitForIdle()
        val rows = (1..12).flatMap { compose.onAllNodesWithText("Row $it").fetchSemanticsNodes() }.filter { it.layoutInfo.isPlaced }
        val middleOfScreen = with(compose.density) { screenWidth.dp.toPx() / 2 }
        val middle = rows.minBy { abs(it.drawnBounds.center.y - middleOfScreen) }
        val scales = rows.map { it.scale }
        assertEquals("$scales", 1f, middle.scale, 0f)
        assertTrue("$scales", scales.first() < 0.9f && scales.last() < 0.9f)
        // They are as much closer to each other.
        val gaps = rows.zipWithNext { upper, lower -> lower.drawnBounds.top - upper.drawnBounds.bottom }
        assertTrue("$gaps", gaps.all { it in 7f..9f })
    }

    @Test
    fun rowsOfAList_keepTheirSizeWithReducedMotion() {
        show(node("List", *(1..12).map { button("Row $it") }.toTypedArray()), isMotionReduced = true)

        assertEquals(listOf(1f, 1f, 1f), (1..3).map { compose.onNodeWithText("Row $it").fetchSemanticsNode().scale })
    }

    @Test
    @Config(qualifiers = SMALL)
    fun scrollView_keepsItsFirstAndLastRowOnASmallScreen() = checkScrolling("ScrollView")

    @Test
    fun scrollView_keepsItsFirstAndLastRowOnALargeScreen() = checkScrolling("ScrollView")

    // No "18:01": here Java's own BreakIterator says where a word ends, and unlike Android's it breaks a time after the colon.
    @Test
    @Config(qualifiers = SMALL)
    fun rowNearTheTop_isNeverNarrowerThanItsLongestWord() {
        val time = label("18.01").also { it.attributes["Style"] = "LargeNumeral" }
        val buttons = node("HStack", button("Resume"), button("Finish"))
        show(node("VStack", time, label("Middle"), buttons))

        assertEquals(listOf(1, 1, 1), listOf("18.01", "Resume", "Finish").map(::lineCount))
    }

    @Test
    @Config(qualifiers = SMALL)
    fun firstRowOfAList_isNeverNarrowerThanItsLongestWord() {
        val time = label("100.01").also { it.attributes["Style"] = "LargeNumeral" }
        show(node("List", time, label("Last")))

        assertEquals(1, lineCount("100.01"))
    }

    @Test
    @Config(qualifiers = SQUARE)
    fun squareScreen_givesEveryRowTheWholeWidth() {
        show(node("VStack", button("First"), label("Middle"), button("Last")))

        assertEquals(180f - 2 * 10f, bounds("First").width, 1f)
        assertEquals(bounds("First").width, bounds("Last").width, 0f)
    }

    private fun checkTallPage(middle: UiNode) {
        show(node("VStack", button("First"), middle, button("Last")))

        assertOnScreen("First")
        assertOnScreen("Last")
        assertTrue("${bounds("First")} ${bounds("Last")}", bounds("First").bottom < bounds("Last").top)
    }

    private fun checkButtonsAtTheEdges() {
        show(
            button("Top").also { it.attributes["VerticalOptions"] = "Start" },
            button("Bottom").also { it.attributes["VerticalOptions"] = "End" },
        )

        assertOnScreen("Top")
        assertOnScreen("Bottom")
        assertTrue("${bounds("Top")}", bounds("Top").top < 30.dp)
    }

    private fun checkScrolling(type: String) {
        val rows = (1..8).map { button("Row $it") }
        show(node(type, label(LONG), *rows.toTypedArray(), button("Last")))

        assertOnScreen(LONG, corner = 4f)
        repeat(6) { compose.onNode(hasScrollAction()).performTouchInput { swipeUp() } }
        compose.waitForIdle()
        assertOnScreen("Last")
    }

    // The corners are quarters of a circle, which are farthest out in the direction of the screen's middle.
    private fun assertOnScreen(text: String, corner: Float = 26f) {
        val bounds = bounds(text)
        val middle = screenWidth / 2f
        val x = maxOf(abs(bounds.left.value - middle), abs(bounds.right.value - middle)) - corner
        val y = maxOf(abs(bounds.top.value - middle), abs(bounds.bottom.value - middle)) - corner
        val farthest = hypot(maxOf(x, 0f), maxOf(y, 0f)) + corner
        assertTrue("$text at $bounds reaches $farthest of $middle", farthest <= middle)
    }

    private val DpRect.width get() = (right - left).value

    private fun bounds(text: String): DpRect = with(compose.density) {
        compose.onNodeWithText(text).fetchSemanticsNode().drawnBounds.run { DpRect(left.toDp(), top.toDp(), right.toDp(), bottom.toDp()) }
    }

    private fun lineCount(text: String): Int {
        val layouts = mutableListOf<TextLayoutResult>()
        compose.onNodeWithText(text, useUnmergedTree = true).performSemanticsAction(SemanticsActions.GetTextLayoutResult) { it(layouts) }
        return layouts.single().lineCount
    }

    private var screenWidth = 0

    private fun show(vararg content: UiNode, isMotionReduced: Boolean = false) {
        val page = node("Page", *content)
        page.attributes["Route"] = "/"
        val root = node("#root", node("NavigationStack", page))
        compose.setContent {
            screenWidth = LocalConfiguration.current.screenWidthDp
            CompositionLocalProvider(LocalReduceMotion provides isMotionReduced) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").also { it.attributes["Text"] = text }

    private companion object {
        const val LONG = "Resume the workout after the break"
    }
}
