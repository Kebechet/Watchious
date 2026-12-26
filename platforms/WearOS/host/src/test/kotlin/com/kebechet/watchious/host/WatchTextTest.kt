package com.kebechet.watchious.host

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w192dp-h192dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
// Else a character is one pixel wide.
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class WatchTextTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun textThatFits_keepsItsSize() {
        assertEquals(32f, sizeOf(layout("Warm up before you run", width = 120)), 0f)
    }

    @Test
    fun wordWiderThanTheControl_getsSmallerInsteadOfBreaking() {
        val layout = layout("Notifications of the app", width = 120)

        assertTrue(sizeOf(layout) in 12f..31f)
        assertTrue(layout.lines().first().startsWith("Notifications"))
    }

    // Android would break it in the middle of "up".
    @Test
    fun wordWithAHyphen_isNotBrokenInAPartOfIt() {
        val layout = layout("Warm-up", width = 105)

        assertTrue("${layout.lines()}", layout.lines() == listOf("Warm-up") || layout.lines() == listOf("Warm-", "up"))
    }

    @Test
    fun textWithMoreLinesThanThereAre_getsSmallerInsteadOfBeingCut() {
        val layout = layout("Start a long outdoor workout", width = 150, maxLines = 2)

        assertTrue(sizeOf(layout) in 12f..31f)
        assertFalse(layout.hasVisualOverflow || layout.isLineEllipsized(1))
    }

    @Test
    fun textThatMayBeCut_keepsItsSize() {
        val layout = layout("Start a long outdoor workout", width = 150, maxLines = 2, canBeCut = true)

        assertEquals(32f, sizeOf(layout), 0f)
        assertTrue(layout.isLineEllipsized(1))
    }

    @Test
    fun wordThatIsTooLongForAnySize_keepsItsSize() {
        assertEquals(32f, sizeOf(layout("https://github.com/Kebechet/Watchious/issues", width = 120)), 0f)
    }

    @Test
    fun smallText_doesNotGetSmaller() {
        assertEquals(10f, sizeOf(layout("Notifications", width = 40, size = 10f)), 0f)
    }

    // Its lines and letters get closer too, or a smaller text would need as much height as before.
    @Test
    fun textThatGetsSmaller_keepsItsProportions() {
        val normal = layout("Run", width = 190)
        val smaller = layout("Notifications", width = 120)

        val ratio = sizeOf(smaller) / sizeOf(normal)
        assertEquals(normal.size.height * ratio, smaller.size.height.toFloat(), 2f)
    }

    private var content: (@Composable () -> Unit)? by mutableStateOf(null)

    private fun layout(text: String, width: Int, size: Float = 32f, maxLines: Int = Int.MAX_VALUE, canBeCut: Boolean = false): TextLayoutResult {
        lateinit var layout: TextLayoutResult
        val isFirst = content == null
        content = {
            Box(Modifier.width(width.dp)) {
                WatchText(
                    text,
                    style = TextStyle(fontSize = size.sp, lineHeight = (size * 1.25f).sp, letterSpacing = 0.5.sp),
                    overflow = TextOverflow.Ellipsis,
                    maxLines = maxLines,
                    canBeCut = canBeCut,
                    onTextLayout = { layout = it },
                )
            }
        }
        if (isFirst) {
            compose.setContent { content?.invoke() }
        }
        compose.waitForIdle()
        return layout
    }

    private fun sizeOf(layout: TextLayoutResult): Float = layout.layoutInput.style.fontSize.value

    private fun TextLayoutResult.lines(): List<String> = (0 until lineCount).map { layoutInput.text.text.substring(getLineStart(it), getLineEnd(it)) }
}
