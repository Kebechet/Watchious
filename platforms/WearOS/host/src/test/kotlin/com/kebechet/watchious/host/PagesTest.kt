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
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.FontScale
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.RoundScreen
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.then
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.io.File
import java.time.Instant
import kotlin.math.hypot
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.ParameterizedRobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// Google's rules for sizes (WO-V1, WO-V2 and WO-V14 in docs/wear-os-quality.md) on every page of the Counter sample and the template's app, as
// the unit tests recorded them (RecordedPagesTests.cs), and on the examples of the reference site (ReferenceSiteTests.cs). Rules rather than pictures to
// compare with: the pages show dates, versions and paths. What each page looked like from its top to its bottom is in artifacts/sample-pictures,
// and the examples' pictures for the site are in artifacts/example-pictures.
@RunWith(ParameterizedRobolectricTestRunner::class)
@Config(
    sdk = [36],
    qualifiers = "w240dp-h240dp-small-notlong-round-watch-xhdpi-keyshidden-nonav",
    instrumentedPackages = ["androidx.wear.compose"],
)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class PagesTest(private val folder: String, private val name: String, private val size: Int, private val fontScale: Float) {
    @get:Rule
    val compose = createComposeRule()

    private val pixels = size * DENSITY
    private val findings = sortedSetOf<String>()

    // Whether the user can bring it onto the screen as a whole.
    private val reached = mutableMapOf<String, Boolean>()

    @Test
    fun page_isReadableAndReachable() {
        SystemClock.setCurrentTimeMillis((10 * 60 + 10) * 60_000L)
        useSampleFonts()
        val tree = UiTree()
        Golden.read(ARTIFACTS.resolve("$folder/$name.golden")).forEach { tree.apply(it.patches) }
        lateinit var view: View
        compose.setContent {
            view = LocalView.current
            DeviceConfigurationOverride(
                DeviceConfigurationOverride.ForcedSize(DpSize(size.dp, size.dp)) then
                    DeviceConfigurationOverride.FontScale(fontScale) then
                    DeviceConfigurationOverride.RoundScreen(true) then
                    configurationOfSize(size),
            ) {
                Box(Modifier.clip(CircleShape).background(Color.Black)) {
                    CompositionLocalProvider(
                        LocalClock provides { Instant.parse("2026-11-24T18:00:00Z").toEpochMilli() },
                        LocalSystemInput provides SystemInput(view.context as Activity),
                    ) {
                        WatchiousScreen(tree.root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
                    }
                }
            }
        }
        compose.waitForIdle()
        scrollToTop()

        val pictures = mutableListOf<Bitmap>()
        do {
            pictures += Bitmap.createBitmap(pixels, pixels, Bitmap.Config.ARGB_8888).also { compose.runOnIdle { view.draw(Canvas(it)) } }
            check(pictures.size < MAX_STEPS) { "The page doesn't end." }
            nodes().forEach(::checkNode)
            checkNeighbours(nodes().filter { it.takesTouches() && it.isShown() && !it.boundsInRoot.isEmpty })
            checkToTheSide()
        } while (scroll())

        if (folder == EXAMPLES) {
            save(pictures.first(), "example-pictures/wearos/$name.png")
        } else {
            save(joined(pictures), "sample-pictures/$name-$size-$fontScale.png")
        }
        findings += reached.filterValues { !it }.keys.map { "$it can't be brought onto the screen" }
        assertEquals("", findings.joinToString("\n"))
    }

    private fun checkNode(node: SemanticsNode) {
        if (!node.isShown()) {
            return
        }
        val isInWheel = node.isInWheel()
        if (node.takesTouches()) {
            val name = "\"${node.name()}\""
            val touch = node.touchBoundsInRoot
            // A list draws the rows at its edges smaller, and at the screen's edges only a part of a control is left.
            val width = maxOf(touch.width / node.scale, node.size.width.toFloat()) / DENSITY
            val height = maxOf(touch.height / node.scale, node.size.height.toFloat()) / DENSITY
            val isWhole = touch.top > 0 && touch.bottom < pixels
            if (isWhole && (width < SMALLEST_TARGET - 0.5f || height < SMALLEST_TARGET - 0.5f)) {
                findings += "$name takes touches on only $width x $height dp"
            }
            reached.merge(name, isOnScreen(node), Boolean::or)
        }
        val layouts = mutableListOf<TextLayoutResult>()
        node.config.getOrNull(SemanticsActions.GetTextLayoutResult)?.action?.invoke(layouts)
        layouts.filter { it.layoutInput.text.isNotBlank() }.forEach { checkText(node, it, isInWheel) }
    }

    // Compose gives a small control a larger area for touches, but not where another one is.
    private fun checkNeighbours(controls: List<SemanticsNode>) {
        for (control in controls) {
            val parents = generateSequence(control.parent) { it.parent }.map { it.id }.toSet()
            for (other in controls) {
                val isPart = other.id in parents || generateSequence(other.parent) { it.parent }.any { it.id == control.id }
                val shared = control.touchBoundsInRoot.intersect(other.boundsInRoot)
                if (other.id != control.id && !isPart && shared.width > 1 && shared.height > 1) {
                    findings += "\"${control.name()}\" is too close to \"${other.name()}\""
                }
            }
        }
    }

    private fun SemanticsNode.takesTouches(): Boolean = SemanticsActions.OnClick in config || SemanticsActions.SetText in config

    // A ViewThatFits has the choices that didn't fit too, but doesn't place them.
    private fun SemanticsNode.isShown(): Boolean =
        SemanticsProperties.HideFromAccessibility !in config && layoutInfo.isPlaced && positionInRoot.x < pixels * 2

    private fun checkText(node: SemanticsNode, layout: TextLayoutResult, isInWheel: Boolean) {
        val text = layout.layoutInput.text.text
        val style = layout.layoutInput.style
        val fontSize = with(layout.layoutInput.density) { style.fontSize.toPx() } / DENSITY
        if (fontSize < SMALLEST_TEXT && style.fontSize != FOOTNOTE_SIZE) {
            findings += "\"$text\" is only $fontSize dp high"
        }
        val isCut = layout.hasVisualOverflow || (0 until layout.lineCount).any { layout.isLineEllipsized(it) }
        if (isCut && text !in CUT_ON_PURPOSE) {
            findings += "\"$text\" is cut"
        }
        // A path or a type's name can be too long for any size.
        val canFit = layout.longestWord() * SMALLEST_TEXT / fontSize <= layout.size.width
        for (line in 0 until layout.lineCount) {
            val end = layout.getLineEnd(line)
            if (canFit && end < text.length && text[end - 1].isLetterOrDigit() && text[end].isLetterOrDigit()) {
                findings += "\"$text\" is broken after \"${text.take(end)}\""
            }
            if (!isInWheel) {
                val bounds = Rect(layout.getLineLeft(line), layout.getLineTop(line), layout.getLineRight(line), layout.getLineBottom(line))
                reached.merge("Line ${line + 1} of \"$text\"", isInCircle(bounds.scaled(node.scale).translate(node.positionInRoot), inset = 0f), Boolean::or)
            }
        }
    }

    private fun TextLayoutResult.longestWord(): Float =
        Regex("\\S+").findAll(layoutInput.text.text).maxOf { word -> word.range.sumOf { getBoundingBox(it).width.toDouble() } }.toFloat()

    private fun SemanticsNode.name(): String? =
        config.getOrNull(SemanticsProperties.ContentDescription)?.joinToString()
            ?: config.getOrNull(SemanticsProperties.Text)?.joinToString { it.text }
            ?: children.firstNotNullOfOrNull { it.name() }
            ?: config.getOrNull(SemanticsProperties.TestTag)

    // The corners of a control are round, and may lie outside the screen.
    private fun isOnScreen(node: SemanticsNode): Boolean {
        val bounds = node.boundsInRoot
        val isWhole = bounds.width >= node.drawnSize.width - 1 && bounds.height >= node.drawnSize.height - 1
        // An edge button spans the screen, whose shape it has.
        val isEdgeButton = bounds.width == pixels.toFloat()
        return isWhole && (isEdgeButton || isInCircle(bounds, inset = minOf(bounds.width, bounds.height) * 0.29f))
    }

    private fun Rect.scaled(scale: Float) = Rect(topLeft * scale, size * scale)

    private fun isInCircle(bounds: Rect, inset: Float): Boolean {
        val middle = pixels / 2f
        val inner = bounds.deflate(inset)
        return listOf(inner.topLeft, inner.topRight, inner.bottomLeft, inner.bottomRight).all { (it - Offset(middle, middle)).getDistance() <= middle + TOLERANCE }
    }

    // Of a Picker, which shows a few of its options at a time.
    private fun SemanticsNode.isInWheel(): Boolean = generateSequence(parent) { it.parent }.any { it.config.getOrNull(SemanticsProperties.Role) == Role.ValuePicker }

    private fun nodes(): List<SemanticsNode> {
        fun all(node: SemanticsNode): List<SemanticsNode> = listOf(node) + node.children.flatMap(::all)
        return compose.onAllNodes(isRoot(), useUnmergedTree = true).fetchSemanticsNodes().flatMap(::all)
    }

    // A tab's own page before the tabs.
    private fun scroll(): Boolean {
        val target = nodes().lastOrNull { node ->
            val range = node.config.getOrNull(SemanticsProperties.VerticalScrollAxisRange)
            range != null && range.value() < range.maxValue() && SemanticsActions.ScrollBy in node.config && node.positionInRoot.x < pixels && !node.isInWheel()
        } ?: return false
        compose.runOnUiThread { target.config[SemanticsActions.ScrollBy].action!!(0f, pixels * 0.2f) }
        compose.waitForIdle()
        return true
    }

    // What the horizontal ScrollViews show when they scroll. A TabView's pages fill the screen.
    private fun checkToTheSide() {
        val rows = nodes().filter { node ->
            val range = node.config.getOrNull(SemanticsProperties.HorizontalScrollAxisRange)
            range != null && range.maxValue() > 0 && SemanticsActions.ScrollBy in node.config && !node.boundsInRoot.isEmpty && node.size.height < pixels / 2
        }
        for (row in rows) {
            val range = row.config[SemanticsProperties.HorizontalScrollAxisRange]
            fun scrollBy(distance: Float) {
                compose.runOnUiThread { row.config[SemanticsActions.ScrollBy].action!!(distance, 0f) }
                compose.waitForIdle()
            }
            val before = range.value()
            scrollBy(-before)
            nodes().forEach(::checkNode)
            while (range.value() < range.maxValue()) {
                scrollBy(pixels * 0.3f)
                nodes().forEach(::checkNode)
            }
            scrollBy(before - range.value())
        }
    }

    // Where a page with StartsAtEnd isn't yet.
    private fun scrollToTop() {
        for (node in nodes()) {
            val range = node.config.getOrNull(SemanticsProperties.VerticalScrollAxisRange) ?: continue
            if (range.value() > 0 && SemanticsActions.ScrollBy in node.config && !node.isInWheel()) {
                compose.runOnUiThread { node.config[SemanticsActions.ScrollBy].action!!(0f, -pixels * 100f) }
                compose.waitForIdle()
            }
        }
    }

    private fun joined(pictures: List<Bitmap>): Bitmap {
        val shown = pictures.filterIndexed { index, _ -> index % 3 == 0 }.take(12) + pictures.last()
        val row = Bitmap.createBitmap(shown.size * (pixels + 8), pixels, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(row)
        canvas.drawColor(android.graphics.Color.GRAY)
        shown.forEachIndexed { index, picture -> canvas.drawBitmap(picture, index * (pixels + 8f), 0f, null) }
        return row
    }

    private fun save(picture: Bitmap, path: String) {
        val file = ARTIFACTS.resolve(path)
        file.parentFile!!.mkdirs()
        file.outputStream().use { picture.compress(Bitmap.CompressFormat.PNG, 100, it) }
    }

    private fun configurationOfSize(size: Int) = DeviceConfigurationOverride { content ->
        val configuration = Configuration(LocalConfiguration.current).apply {
            screenWidthDp = size
            screenHeightDp = size
        }
        CompositionLocalProvider(LocalConfiguration provides configuration, content = content)
    }

    companion object {
        private val ARTIFACTS = File(System.getProperty("watchious.artifacts")!!)
        private const val SAMPLE = "sample-pages"
        private const val EXAMPLES = "examples"

        private const val DENSITY = 2
        private const val SMALLEST_TARGET = 48f
        private const val SMALLEST_TEXT = 12f

        // Google allows it for text that isn't essential, and TextStyle.Footnote is for that.
        private val FOOTNOTE_SIZE = 10.sp

        // The Text page shows what LineBreakMode and MaxLines do.
        private val CUT_ON_PURPOSE = setOf("Three sets of twelve squats, then rest for a minute")

        // In pixels: a line of text has some space around its letters.
        private const val TOLERANCE = 6f

        private const val MAX_STEPS = 400

        @JvmStatic
        @ParameterizedRobolectricTestRunner.Parameters(name = "{0} {1} {2} {3}")
        fun pages(): List<Array<Any>> =
            namesIn(SAMPLE).flatMap { name -> listOf(192 to 2f, 227 to 2f, 192 to 1f).map { (size, scale) -> arrayOf<Any>(SAMPLE, name, size, scale) } } +
                namesIn(EXAMPLES).map { arrayOf<Any>(EXAMPLES, it, 227, 1f) }

        private fun namesIn(folder: String): List<String> {
            val names = ARTIFACTS.resolve(folder).listFiles().orEmpty().filter { it.extension == "golden" }.map { it.nameWithoutExtension }.sorted()
            check(names.isNotEmpty() || System.getenv("CI") != "true") { "No recorded pages in $ARTIFACTS/$folder: run the unit tests first." }
            return names
        }
    }
}
