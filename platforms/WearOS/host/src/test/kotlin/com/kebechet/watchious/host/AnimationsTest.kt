package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.click
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasProgressBarRangeInfo
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.LocalReduceMotion
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Animated changes, and controls that come and go (https://github.com/Kebechet/Watchious/issues/126).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class AnimationsTest {
    @get:Rule
    val compose = createComposeRule()

    private var isAmbient by mutableStateOf(false)
    private var isMotionReduced by mutableStateOf(false)
    private lateinit var view: View
    private val dispatched = mutableListOf<Long>()

    @Test
    fun background_goesToItsNewColorInTheTimeOfItsAnimation() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        show(box)

        change { box.attributes["Background"] = "#0000FFFF" }
        assertColor(255, 0, 0)

        advance(500)
        assertColor(141, 83, 161)

        advance(600)
        assertColor(0, 0, 255)
    }

    @Test
    fun background_withoutAnAnimationIsThereAtOnce() {
        val box = box("Background" to "#FF0000FF")
        show(box)

        change { box.attributes["Background"] = "#0000FFFF" }

        assertColor(0, 0, 255)
    }

    @Test
    fun animation_thatComesWithTheChangeIsForIt() {
        val box = box("Background" to "#FF0000FF")
        show(box)

        change {
            box.attributes["Animation"] = "Linear 1"
            box.attributes["Background"] = "#0000FFFF"
        }
        advance(500)

        assertColor(141, 83, 161)
    }

    @Test
    fun background_goesOnFromWhereItIsWhenItChangesAgain() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        show(box)
        change { box.attributes["Background"] = "#0000FFFF" }
        advance(500)

        change { box.attributes["Background"] = "#FF0000FF" }
        assertColor(141, 83, 161)

        advance(500)
        assertColor(196, 74, 111)
    }

    @Test
    fun background_fadesBetweenAColorAndAGradient() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        show(box)

        change { box.attributes["Background"] = "linear 0 0 1 0 #0000FFFF 0 #0000FFFF 1" }
        advance(500)
        val (red, _, blue) = colorOfBox()
        assertTrue("$red $blue", red in 50..80 && blue in 110..140)

        advance(600)
        assertColor(0, 0, 255)
    }

    @Test
    fun gradient_movesItsStops() {
        val box = box("Background" to "radial 0.5 0.5 1 #FF0000FF 0 #FF0000FF 1", "Animation" to "Linear 1")
        show(box)

        change { box.attributes["Background"] = "radial 0.5 0.5 2 #0000FFFF 0 #0000FFFF 1" }
        advance(500)

        assertColor(141, 83, 161)
    }

    @Test
    fun pageBackground_hasAnAnimationOfItsOwn() {
        show(box())
        change {
            page.attributes["Background"] = "#FF0000FF"
            page.attributes["BackgroundAnimation"] = "Linear 1"
        }
        advance(500)

        assertColor(128, 0, 0)
    }

    @Test
    fun opacity_changesWithTheAnimation() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        show(box)

        change { box.attributes["Opacity"] = "0" }
        advance(500)
        assertColor(128, 0, 0)

        advance(600)
        assertColor(0, 0, 0)
    }

    @Test
    fun easings_areSwiftUIs() {
        val box = box("Background" to "#FF0000FF", "Opacity" to "0")
        show(box)
        val shares = listOf("Linear 1", "EaseIn 1", "EaseOut 1", "EaseInOut 1").map { animation ->
            change {
                box.attributes["Animation"] = animation
                box.attributes["Opacity"] = "1"
            }
            advance(250)
            val share = colorOfBox().first / 255f
            change {
                box.attributes.remove("Animation")
                box.attributes["Opacity"] = "0"
            }
            share
        }

        // Of cubic Bezier curves with the control points (0.42, 0) and (0.58, 1) at a quarter of the time.
        listOf(0.25f, 0.09f, 0.38f, 0.13f).zip(shares).forEach { (expected, share) -> assertEquals("$shares", expected, share, 0.025f) }
    }

    @Test
    fun spring_withABounceGoesPastItsEnd() {
        val progress = node("ProgressView", "Value" to "0.2", "Animation" to "Spring 0.4 0.5")
        show(progress)

        change { progress.attributes["Value"] = "0.5" }
        val lit = (1..40).map {
            advance(20)
            litPixels()
        }

        assertTrue("$lit", lit.max() > lit.last() * 1.02)
    }

    @Test
    fun progress_fillsWithTheAnimationAndTalkBackHearsWhereItGoes() {
        val progress = node("ProgressView", "Value" to "0", "Animation" to "Linear 1")
        show(progress)
        val empty = litPixels()

        change { progress.attributes["Value"] = "1" }
        advance(500)
        val half = litPixels()
        compose.onNode(hasProgress(1f)).assertIsDisplayed()
        advance(600)
        val full = litPixels()

        assertTrue("$empty $half $full", empty < half * 0.7 && half < full * 0.8)
    }

    @Test
    fun gauge_fillsWithTheAnimation() {
        val gauge = node("Gauge", "Value" to "0", "From" to "0", "Through" to "10", "Style" to "CircularCapacity", "Animation" to "Linear 1")
        show(gauge)
        val empty = litPixels()

        change { gauge.attributes["Value"] = "10" }
        advance(500)
        val half = litPixels()
        advance(600)
        val full = litPixels()

        assertTrue("$empty $half $full", empty < half && half < full)
    }

    @Test
    fun textColor_changesWithTheAnimation() {
        val label = label("\u2588\u2588\u2588", "TextColor" to "#FF0000FF", "Animation" to "Linear 1")
        show(label)

        change { label.attributes["TextColor"] = "#0000FFFF" }
        advance(500)

        val (red, _, blue) = colorAt(compose.onNodeWithText("\u2588\u2588\u2588"))
        assertTrue("$red $blue", red in 131..151 && blue in 151..171)
    }

    @Test
    fun reducedMotion_changesEverythingAtOnce() {
        isMotionReduced = true
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        val digits = label("1", "ContentTransition" to "NumericText")
        show(box, digits)
        val gone = label("Gone", "Transition" to "Opacity")
        val stack = page.children[0]
        change { stack.children.add(gone) }
        compose.onNodeWithText("Gone").assertIsDisplayed()
        val topWithGone = topOf("1")

        change {
            box.attributes["Background"] = "#0000FFFF"
            digits.children[0].text = "2"
            stack.children.remove(gone)
        }

        assertColor(0, 0, 255)
        assertFalse(topOf("2") == topWithGone)
        val now = draw()
        advance(1000)
        assertTrue(draw().sameAs(now))
    }

    @Test
    fun reducedMotion_endsWhatIsMoving() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 10")
        show(box)
        change { box.attributes["Background"] = "#0000FFFF" }
        advance(1000)

        change { isMotionReduced = true }
        advance(50)

        assertColor(0, 0, 255)
    }

    @Test
    fun dimmedScreen_comesAndGoesAtOnce() {
        val box = box("Background" to "#FF0000FF", "Animation" to "Linear 1")
        show(box)

        change { isAmbient = true }
        assertColor(0, 0, 0)

        change { isAmbient = false }
        assertColor(255, 0, 0)
    }

    @Test
    fun controls_areThereAtOnceOnANewPage() {
        show(box("Background" to "#FF0000FF", "Transition" to "Opacity"))

        assertColor(255, 0, 0)
    }

    @Test
    fun transition_fadesANewControlInWhileTheOthersMakeRoom() {
        val last = label("Last")
        val stack = stack(label("First"), last)
        show(stack)
        val top = topOf("Last")

        change { stack.children.add(1, box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1")) }
        assertEquals(top, topOf("Last"), 0.6f)

        advance(500)
        val (red) = colorOfBox()
        assertTrue("$red", red in 118..138)
        val halfway = topOf("Last")

        advance(600)
        assertColor(255, 0, 0)
        // The box and its gap, half of which move what is above it up.
        assertEquals(top + (BOX + SPACING) / 2, topOf("Last"), 1f)
        assertEquals(top + (BOX + SPACING) / 4, halfway, 2f)
    }

    @Test
    fun transition_keepsARemovedControlUntilItHasLeft() {
        val box = box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1")
        val stack = stack(label("First"), box, label("Last"))
        show(stack)
        val top = topOf("Last")
        val place = compose.onNodeWithText(BOX_TEXT).getUnclippedBoundsInRoot()

        change { stack.children.remove(box) }
        // For TalkBack and a finger it is gone.
        compose.onNodeWithText(BOX_TEXT).assertDoesNotExist()
        assertEquals(top, topOf("Last"), 0.6f)

        advance(500)
        val x = ((place.left + place.right).value / 2 * DENSITY).toInt()
        val picture = draw()
        val fading = (0 until view.height).map { colorOf(picture, x, it) }.filter { it.second < 30 }.maxOf { it.first }
        assertTrue("$fading", fading in 118..138)

        advance(600)
        assertEquals(top - (BOX + SPACING) / 2, topOf("Last"), 1f)
    }

    @Test
    fun transition_runsWhenIsVisibleChanges() {
        val box = box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1")
        val stack = stack(box, label("Last"))
        show(stack)

        change { box.attributes["IsVisible"] = "false" }
        advance(500)
        val leaving = topOf("Last")
        // It turns round halfway.
        change { box.attributes.remove("IsVisible") }
        advance(1100)
        assertColor(255, 0, 0)
        val back = topOf("Last")

        change { box.attributes["IsVisible"] = "false" }
        advance(1100)
        val gone = topOf("Last")

        assertTrue("$gone $leaving $back", gone < leaving && leaving < back)
    }

    @Test
    fun leavingButton_canNotBePressed() {
        val button = node("Button", "Text" to "Stop", "Transition" to "Opacity", "Animation" to "Linear 1").also { it.events["click"] = 7 }
        val stack = stack(button)
        show(stack)
        val place = compose.onNodeWithText("Stop").getUnclippedBoundsInRoot()
        val center = androidx.compose.ui.geometry.Offset((place.left + place.right).value / 2 * DENSITY, (place.top + place.bottom).value / 2 * DENSITY)

        change { stack.children.remove(button) }
        advance(100)
        compose.onRoot().performTouchInput { click(center) }
        advance(100)

        assertEquals(emptyList<Long>(), dispatched)
    }

    @Test
    fun transition_scalesAndSlides() {
        val scaling = box("Background" to "#FF0000FF", "Transition" to "Scale", "Animation" to "Linear 1")
        val sliding = box("Background" to "#0000FFFF", "Transition" to "Slide", "Animation" to "Linear 1")
        val stack = stack()
        show(stack)

        change { stack.children.add(scaling) }
        advance(500)
        val scaled = reach { red, _, blue -> red > 200 && blue < 50 }
        change {
            stack.children.clear()
            stack.children.add(sliding)
        }
        advance(1100)
        val whole = reach { red, _, blue -> blue > 200 && red < 50 }
        change { stack.children.clear() }
        advance(500)
        val slid = reach { red, _, blue -> blue > 200 && red < 50 }

        assertEquals(BOX * DENSITY, whole.last - whole.first + 1f, 2f)
        assertEquals(BOX * DENSITY / 2, scaled.last - scaled.first + 1f, 4f)
        assertEquals((whole.first + whole.last) / 2f, (scaled.first + scaled.last) / 2f, 2f)
        assertEquals(whole.first + BOX * DENSITY / 2, slid.first.toFloat(), 4f)
    }

    @Test
    fun transition_worksInAnHStackAZStackACardAndAScrollView() {
        for (container in listOf("HStack", "ZStack", "Card", "ScrollView")) {
            val parent = node(container).with(label("$container first"))
            compose.mainClock.autoAdvance = true
            if (container == "HStack") show(parent) else change { page.children[0] = parent }
            compose.mainClock.autoAdvance = false

            val new = box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1")
            change { parent.children.add(new) }
            advance(500)
            val (red) = colorOfBox()
            assertTrue("$container $red", red in 100..200)

            advance(600)
            assertColor(255, 0, 0)
            change { parent.children.remove(new) }
            advance(1100)
            compose.onNodeWithText(BOX_TEXT).assertDoesNotExist()
        }
    }

    @Test
    fun transition_ofACellMovesTheWholeRowOfAGrid() {
        val row = node("GridRow").with(
            box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1"),
            label("New", "Transition" to "Opacity", "Animation" to "Linear 1"),
        )
        val grid = node("Grid").with(node("GridRow").with(label("A"), label("B")), node("GridRow").with(label("C"), label("D")))
        show(grid)
        val top = topOf("C")

        change { grid.children.add(1, row) }
        assertEquals(top, topOf("C"), 0.6f)
        advance(500)
        val halfway = topOf("C")
        advance(600)
        val end = topOf("C")

        assertTrue("$top $halfway $end", top + 5 < halfway && halfway + 5 < end)
    }

    @Test
    fun newRowOfAList_fadesInWhileTheOthersMove() {
        val list = node("List").with(label("First"), label("Last"))
        show(list)
        val top = topOf("Last")

        change { list.children.add(1, box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1")) }
        advance(500)
        val (red) = colorOfBox()
        advance(1000)
        val end = topOf("Last")

        assertTrue("$red", red in 100..160)
        assertColor(255, 0, 0)
        assertTrue("$top $end", end > top + BOX)
    }

    // The list knows from where a row comes only when it has animated it before.
    @Test
    fun firstNewRowOfAList_movesTheOthersFromWhereTheyWere() {
        val list = node("List").with(label("First"), box("Background" to "#0000FFFF"))
        show(list)
        val top = topOfBlue()

        change { list.children.add(1, node("Label", "Transition" to "Opacity", "HeightRequest" to "20")) }
        val tops = (1..60).map {
            advance(16)
            topOfBlue()
        }

        assertTrue("$top $tops", tops.zipWithNext().all { (one, next) -> next >= one - 1 } && tops.first() >= top - 1 && tops.last() > top + 20 * DENSITY)
    }

    @Test
    fun listInPlaceOfASpinner_comesWithItsTransition() {
        show(node("ProgressView", "Transition" to "Opacity", "Animation" to "Linear 1"))

        change {
            page.children.clear()
            page.children += node("List", "Transition" to "Opacity", "Animation" to "Linear 1").with(label("Above"), label("In the middle"), box("Background" to "#FF0000FF"))
        }
        compose.onNode(hasProgressBarRangeInfo(ProgressBarRangeInfo.Indeterminate)).assertDoesNotExist()
        advance(500)
        val (red) = colorOfBox()
        advance(600)

        assertTrue("$red", red in 100..160)
        assertColor(255, 0, 0)
    }

    @Test
    fun childOfAPage_doesNotComeAgainWithAList() {
        show(label("Loading"))
        change { page.children += box("Background" to "#FF0000FF", "Transition" to "Opacity", "Animation" to "Linear 1") }
        advance(1500)

        change { page.children += node("List") }

        assertColor(255, 0, 0)
    }

    @Test
    fun numericText_rollsOnlyWhatIsDrawn() {
        val label = label("128", "ContentTransition" to "NumericText", "Animation" to "Linear 1")
        show(label)
        val before = draw()

        change { label.children[0].text = "129" }
        compose.onNodeWithText("129").assertIsDisplayed()
        assertTrue(draw().sameAs(before))

        advance(500)
        val rolling = draw()
        advance(600)
        val end = draw()

        assertFalse(rolling.sameAs(before))
        assertFalse(rolling.sameAs(end))
        // "12" stays as it is.
        val place = compose.onNodeWithText("129").getUnclippedBoundsInRoot()
        val changed = (0 until end.width).filter { x -> (0 until end.height).any { y -> rolling.getPixel(x, y) != end.getPixel(x, y) } }
        assertTrue("$changed $place", changed.min() > (place.left + (place.right - place.left) * 0.6f).value * DENSITY)
    }

    @Test
    fun numericText_rollsUpToALargerNumberAndDownToASmallerOne() {
        val label = label("8", "ContentTransition" to "NumericText", "Animation" to "Linear 1")
        show(label)

        val (up, nine) = rollTo(label, "9")
        val (down, eight) = rollTo(label, "8")

        assertTrue("$up $nine $down $eight", up > nine + 0.5 && down < eight - 0.5)
    }

    @Test
    fun number_isTheOneOfAllDigits() {
        assertEquals(listOf(959.0, 1000.0, -5.0, -12.0, 0.0), listOf("9:59", "1,000 kcal", "-5\u00B0", "\u221212", "Done").map(::number))
        // Arabic digits, and the mark before an Arabic minus.
        assertEquals(listOf(959.0, -12.0), listOf("\u0669:\u0665\u0669", "\u061C-\u0661\u0662").map(::number))
    }

    // How high the text is, shortly before its end and there.
    private fun rollTo(label: UiNode, text: String): Pair<Double, Double> {
        change { label.children[0].text = text }
        advance(700)
        val rolling = middleOfText()
        advance(400)
        return rolling to middleOfText()
    }

    private fun middleOfText(): Double {
        val picture = draw()
        var sum = 0.0
        var weight = 0.0
        for (y in 0 until picture.height) {
            for (x in 0 until picture.width) {
                val light = android.graphics.Color.red(picture.getPixel(x, y))
                sum += light.toDouble() * y
                weight += light
            }
        }
        return sum / weight
    }

    private fun hasProgress(value: Float) = SemanticsMatcher("has the progress $value") {
        it.config.getOrElseNullable(SemanticsProperties.ProgressBarRangeInfo) { null } == ProgressBarRangeInfo(value, 0f..1f)
    }

    // From the first to the last column with such a pixel.
    private fun reach(isPart: (red: Int, green: Int, blue: Int) -> Boolean): IntRange {
        val picture = draw()
        val columns = (0 until picture.width).filter { x -> (0 until picture.height).any { y -> colorOf(picture, x, y).let { (r, g, b) -> isPart(r, g, b) } } }
        return columns.min()..columns.max()
    }

    private fun topOfBlue(): Int {
        val picture = draw()
        return (0 until picture.height).first { y -> (0 until picture.width).any { x -> colorOf(picture, x, y).let { (red, _, blue) -> blue > 200 && red < 50 } } }
    }

    private fun litPixels(): Int {
        val picture = draw()
        return (0 until picture.width).sumOf { x -> (0 until picture.height).sumOf { y -> android.graphics.Color.blue(picture.getPixel(x, y)) } }
    }

    private fun assertColor(red: Int, green: Int, blue: Int) {
        val color = colorOfBox()
        val distance = listOf(color.first - red, color.second - green, color.third - blue).maxOf { Math.abs(it) }
        assertTrue("$color instead of ${Triple(red, green, blue)}", distance <= 5)
    }

    private fun colorOfBox() = colorAt(compose.onNodeWithText(BOX_TEXT, useUnmergedTree = true))

    // Near its start, where a box has no text.
    private fun colorAt(node: androidx.compose.ui.test.SemanticsNodeInteraction): Triple<Int, Int, Int> {
        val place = node.getUnclippedBoundsInRoot()
        return colorOf(draw(), ((place.left + 6.dp).value * DENSITY).toInt(), ((place.top + 10.dp).value * DENSITY).toInt())
    }

    private fun colorOf(picture: Bitmap, x: Int, y: Int): Triple<Int, Int, Int> = picture.getPixel(x, y).let {
        Triple(android.graphics.Color.red(it), android.graphics.Color.green(it), android.graphics.Color.blue(it))
    }

    private fun topOf(text: String): Float = compose.onNodeWithText(text).getUnclippedBoundsInRoot().top.value

    private fun draw(): Bitmap {
        val picture = Bitmap.createBitmap(view.width, view.height, Bitmap.Config.ARGB_8888)
        compose.runOnIdle { view.draw(Canvas(picture).also { it.drawColor(android.graphics.Color.BLACK) }) }
        return picture
    }

    private fun advance(milliseconds: Long) = compose.mainClock.advanceTimeBy(milliseconds)

    // As one batch from C#, and drawn once.
    private fun change(block: () -> Unit) {
        compose.runOnIdle(block)
        compose.waitForIdle()
        compose.mainClock.advanceTimeByFrame()
        compose.waitForIdle()
    }

    private lateinit var page: UiNode

    private fun show(vararg controls: UiNode) {
        compose.mainClock.autoAdvance = false
        page = node("Page", "Route" to "/").with(controls.singleOrNull()?.takeIf { it.type in CONTAINERS } ?: stack(*controls))
        val root = UiNode(0, "#root").with(node("NavigationStack").with(page))
        compose.setContent {
            view = LocalView.current
            CompositionLocalProvider(LocalIsAmbient provides isAmbient, LocalReduceMotion provides isMotionReduced) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { handler, _, _ -> dispatched += handler })
            }
        }
        compose.waitForIdle()
        advance(1000)
        compose.waitForIdle()
    }

    private fun stack(vararg controls: UiNode) = node("VStack", "Spacing" to "$SPACING").with(*controls)

    private fun box(vararg attributes: Pair<String, String>): UiNode =
        label(BOX_TEXT, "WidthRequest" to "$BOX", "HeightRequest" to "$BOX", "FontSize" to "4", "TextColor" to "#00000000", *attributes)

    private var lastId = 0

    private fun label(text: String, vararg attributes: Pair<String, String>): UiNode =
        node("Label", *attributes).with(node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun node(type: String, vararg attributes: Pair<String, String>): UiNode =
        UiNode(++lastId, type).also { it.attributes.putAll(attributes) }

    private fun UiNode.with(vararg nodes: UiNode): UiNode = also { it.children.addAll(nodes) }

    private companion object {
        const val DENSITY = 2
        const val BOX = 40f
        const val SPACING = 10f
        const val BOX_TEXT = "Box"
        val CONTAINERS = listOf("VStack", "HStack", "ZStack", "Card", "ScrollView", "Grid", "List")
    }
}
