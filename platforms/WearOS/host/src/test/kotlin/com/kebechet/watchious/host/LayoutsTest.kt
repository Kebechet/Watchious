package com.kebechet.watchious.host

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.unit.Dp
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

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
// Else a character is one pixel wide.
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class LayoutsTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun shareRest_eachGetsAnEqualShareUnlessItNeedsMore() {
        assertEquals(listOf(50, 50), shareRest(listOf(0, 20), 100))
        assertEquals(listOf(20, 80), shareRest(listOf(0, 80), 100))
        assertEquals(listOf(0, 30), shareRest(listOf(0, 30), 10))
    }

    @Test
    fun columnWidths_shares_getTheRestByTheirWeight() {
        assertEquals(listOf(20, 40, 30, 10), columnWidths(listOf(20, null, null, null), listOf(null, 2f, 1.5f, 0.5f), listOf(5, 10, 10, 10), 100, fillsWidth = true))
        // Rounding leaves nothing over.
        assertEquals(100, columnWidths(listOf(null, null, null), listOf(1f, 1f, 1f), listOf(0, 0, 0), 100, fillsWidth = true).sum())
    }

    @Test
    fun columnWidths_auto_isAsWideAsItsWidestCellAndLeavesRoomForTheOthers() {
        assertEquals(listOf(30, 70), columnWidths(listOf(null, null), listOf(null, 1f), listOf(30, 10), 100, fillsWidth = true))
        assertEquals(listOf(70, 30), columnWidths(listOf(null, null), listOf(null, 1f), listOf(200, 30), 100, fillsWidth = true))
    }

    @Test
    fun columnWidths_gridThatDoesNotFill_sharesAreAsWideAsTheirCellsWant() {
        assertEquals(listOf(20, 40), columnWidths(listOf(null, null), listOf(1f, 2f), listOf(20, 10), 100, fillsWidth = false))
        assertEquals(listOf(20, 40), columnWidths(listOf(null, null), listOf(1f, 2f), listOf(20, 10), null, fillsWidth = true))
    }

    @Test
    fun columnWidths_tooLittleSpace_isNeverNegative() {
        assertEquals(listOf(50, 0, 0), columnWidths(listOf(80, null, null), listOf(null, null, 1f), listOf(0, 10, 10), 50, fillsWidth = true))
    }

    @Test
    fun grid_cellsOfAColumn_standBelowEachOther() {
        val grid = node(
            "Grid",
            node("GridRow", label("First name").with("HorizontalOptions", "Start"), label("Ada").with("HorizontalOptions", "End")),
            node("GridRow", label("Born").with("HorizontalOptions", "Start"), label("1815").with("HorizontalOptions", "End")),
            label("Across"),
        )
        show(node("VStack", grid))

        assertEquals(bounds("First name").left.value, bounds("Born").left.value, 1f)
        assertEquals(bounds("Ada").right.value, bounds("1815").right.value, 1f)
        assertTrue(bounds("Born").top >= bounds("First name").bottom && bounds("Across").top >= bounds("Born").bottom)
        assertEquals((bounds("Born").left + bounds("1815").right).value / 2, bounds("Across").center.value, 1f)
    }

    @Test
    fun gridRow_cellThatIsNotVisible_givesUpItsPlace() {
        val hidden = label("Hidden").with("IsVisible", "false")
        show(node("Grid", node("GridRow", hidden, label("A")), node("GridRow", label("B"), label("C"))))

        assertEquals(bounds("A").center.value, bounds("B").center.value, 1f)
    }

    @Test
    fun overlay_placesItsChildrenWithinTheLargest() {
        val overlay = node(
            "ZStack",
            label("Corner").with("HorizontalOptions", "End").with("VerticalOptions", "End"),
            node("VStack", label("In the middle")),
        ).with("WidthRequest", "120").with("HeightRequest", "100")
        show(overlay)

        assertEquals(113.5f, bounds("In the middle").center.value, 1f)
        assertEquals(113.5f + 60, bounds("Corner").right.value, 1f)
        assertEquals(113.5f + 50, bounds("Corner").bottom.value, 1f)
    }

    @Test
    fun spacer_onAPage_pushesTheRestToTheBottom() {
        show(label("Top"), node("Spacer"), label("Bottom"))

        assertTrue("${bounds("Top")} ${bounds("Bottom")}", bounds("Top").top < 40.dp && bounds("Bottom").bottom > 187.dp)
    }

    @Test
    fun spacer_inAStackInAStack_getsTheFreeHeight() {
        show(node("VStack", label("Top"), node("VStack", label("Second"), node("Spacer"), label("Bottom"))))

        assertTrue("${bounds("Second")} ${bounds("Bottom")}", bounds("Second").top < 70.dp && bounds("Bottom").bottom > 187.dp)
    }

    @Test
    fun spacer_inARow_pushesTheRestToTheEnd() {
        show(node("VStack", label("Above"), node("HStack", label("Left"), node("Spacer"), label("Right")), label("Below")))

        assertTrue("${bounds("Left")} ${bounds("Right")}", bounds("Left").left < 25.dp && bounds("Right").right > 202.dp)
    }

    @Test
    fun spacer_inContentThatScrolls_isOnlyAsHighAsItsMinLength() {
        show(node("ScrollView", label("Above"), node("Spacer").with("MinLength", "20"), label("Below")))

        assertEquals(20f, (bounds("Below").top - bounds("Above").bottom).value, 1f)
    }

    @Test
    fun viewThatFits_showsTheFirstChildThatFits() {
        show(node("ViewThatFits", node("HStack", label(LONG), label(LONG)), label("Short enough"), label("Shorter")))

        compose.onNodeWithText("Short enough").assertIsDisplayed()
        compose.onNodeWithText("Shorter").assertIsNotDisplayed()
    }

    @Test
    fun viewThatFits_rowWithASpacer_fitsOnlyIfItsTextsDo() {
        val tooWide = node("HStack", label(LONG), node("Spacer"), label(LONG))
        show(node("ViewThatFits", tooWide, node("HStack", label("Left"), node("Spacer"), label("Right")), label("Last")))

        compose.onNodeWithText("Left").assertIsDisplayed()
    }

    @Test
    fun viewThatFits_nothingFits_showsTheLast() {
        show(node("ViewThatFits", label(LONG), label("$LONG today")))

        compose.onNodeWithText("$LONG today").assertIsDisplayed()
    }

    @Test
    fun viewThatFits_onlyVertical_letsTheTextWrap() {
        show(node("ViewThatFits", label(LONG), label("Short")).with("Axes", "Vertical"))

        compose.onNodeWithText(LONG).assertIsDisplayed()
    }

    @Test
    fun viewThatFits_inAGridOnAFullPage_leavesTheGridItsHeight() {
        val grid = node("Grid", node("GridRow", node("ViewThatFits", label("First"))), node("GridRow", label("Second")), node("GridRow", label("Third")))
        val large = label("Large").with("HeightRequest", "150")
        show(grid, node("Spacer"), large)

        assertTrue("${bounds("Third")} ${bounds("Large")}", bounds("Third").bottom <= bounds("Large").top)
    }

    // The round screen leaves the first child too little width, which shows only once it is laid out. When it then was only asked for its
    // size and not measured, Compose tried to measure it again and again, and the app hung.
    @Test(timeout = 30_000)
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 1.24f)
    fun viewThatFits_shownChildIsTooWideForTheRoundScreen_showsTheNext() {
        show(node("ViewThatFits", node("VStack", label("Resume the workout"), label("after it")), label("Resume")), label("Low"), label("$LONG today"))

        compose.onNodeWithText("Resume").assertIsDisplayed()
    }

    // On its first layout the grid isn't yet narrowed to the round screen, whose side then hides a part of the text.
    @Test
    fun viewThatFits_inAGridAtTheTop_showsWhatFitsOnceTheGridHasItsPlace() {
        val wide = label("142 bpm").with("Style", "Headline")
        val grid = node("Grid", node("GridRow", node("ViewThatFits", wide, label("142")), label("5:12"))).with("ColumnDefinitions", "1* 1*")
        show(grid, node("Spacer"), button("Pause"))

        compose.onNodeWithText("142 bpm").assertIsDisplayed()
        compose.onNodeWithText("142").assertIsNotDisplayed()
    }

    @Test
    fun viewThatFits_movesToAWiderPartOfTheScreen_showsWhatFitsThere() {
        val content = node("ViewThatFits", node("VStack", label("Resume the workout now")), label("Resume")).with("VerticalOptions", "Start")
        show(content)
        compose.onNodeWithText("Resume").assertIsDisplayed()

        compose.runOnIdle { content.attributes["VerticalOptions"] = "Center" }

        compose.onNodeWithText("Resume the workout now").assertIsDisplayed()
    }

    @Test
    fun labeledContent_bothFit_standBesideEachOther() {
        show(node("LabeledContent").with("Text", "Distance").with("Value", "5.2 km"))

        assertEquals(bounds("Distance").top.value, bounds("5.2 km").top.value, 1f)
        assertTrue(bounds("5.2 km").left > bounds("Distance").right)
    }

    @Test
    fun labeledContent_longTexts_wrapBesideEachOther() {
        show(node("LabeledContent").with("Text", "Average heart rate").with("Value", "132 beats per minute"))

        assertTrue(bounds("132 beats per minute").left > bounds("Average heart rate").right)
    }

    // Beside the label, its longest word would be broken into two.
    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 2f)
    fun labeledContent_wordIsWiderThanItsShare_theValueStandsBelow() {
        show(node("LabeledContent").with("Text", "State").with("Value", "Discharging"))

        assertTrue(bounds("Discharging").top >= bounds("State").bottom)
        assertEquals(bounds("State").left.value, bounds("Discharging").left.value, 1f)
    }

    @Test
    @Config(qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav", fontScale = 2f)
    fun labeledContent_getsAShorterValue_standsBesideTheLabelAgain() {
        val row = node("LabeledContent").with("Text", "State").with("Value", "Discharging")
        show(row)

        compose.runOnIdle { row.attributes["Value"] = "Full" }

        assertEquals(bounds("State").top.value, bounds("Full").top.value, 1f)
        assertTrue(bounds("Full").left > bounds("State").right)
    }

    private val DpRect.center: Dp get() = (left + right) / 2

    private fun bounds(text: String): DpRect = compose.onNodeWithText(text, useUnmergedTree = true).getUnclippedBoundsInRoot()

    private fun show(vararg content: UiNode) {
        val page = node("Page", *content).with("Route", "/")
        val root = node("#root", node("NavigationStack", page))
        compose.setContent { WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun button(text: String) = node("Button").with("Text", text)

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }

    private companion object {
        const val LONG = "Resume the workout after the break"
    }
}
