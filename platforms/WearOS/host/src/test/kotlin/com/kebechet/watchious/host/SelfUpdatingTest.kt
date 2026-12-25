package com.kebechet.watchious.host

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.onNodeWithContentDescription
import java.time.Instant
import java.util.TimeZone
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

// The texts and rings that the watch updates by itself (https://github.com/Kebechet/Watchious/issues/121).
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "en-rUS-w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
internal class SelfUpdatingTest {
    @get:Rule
    val compose = createComposeRule()

    private val timeZone = TimeZone.getDefault()
    private var isAmbient by mutableStateOf(false)
    private var ambientUpdates by mutableIntStateOf(0)

    // How far the watch's clock is ahead of the test's, which runs only while the app does.
    private var sleptFor = 0L

    @Before
    fun setUp() {
        TimeZone.setDefault(TimeZone.getTimeZone("UTC"))
        compose.mainClock.autoAdvance = false
    }

    @After
    fun resetTimeZone() {
        TimeZone.setDefault(timeZone)
    }

    @Test
    fun countdown_countsWholeSecondsToZeroAndStaysThere() {
        show(timer(start = 0, end = 3_000))

        assertTexts(0 to "0:03", 990 to "0:03", 1_050 to "0:02", 2_050 to "0:01", 2_990 to "0:01", 3_050 to "0:00", 60_000 to "0:00")
    }

    @Test
    fun stopwatch_countsUpToTheEnd() {
        show(timer(start = 0, end = 3_000, countsDown = false))

        assertTexts(0 to "0:00", 990 to "0:00", 1_050 to "0:01", 3_050 to "0:03", 60_000 to "0:03")
    }

    @Test
    fun timer_waitsForItsStart() {
        show(timer(start = 2_000, end = 3_602_000))

        assertTexts(0 to "1:00:00", 1_900 to "1:00:00", 3_050 to "59:59")
    }

    @Test
    fun dimmedCountdown_hidesTheSecondsAndChangesWithTheMinute() {
        isAmbient = true
        show(timer(start = 0, end = 120_000))

        assertTexts(0 to "2:--", 1_050 to "1:--", 60_900 to "1:--", 61_050 to "0:--", 121_050 to "0:00")
    }

    // The watch sleeps between the updates of the dimmed screen, and with it every delay.
    @Test
    fun dimmedStopwatch_followsTheSystemsUpdates() {
        isAmbient = true
        show(label("Date" to at(0), "DateStyle" to "Timer"))
        assertText("0:--")

        sleptFor = 7 * 60_000L
        change { ambientUpdates++ }

        assertTexts(100 to "7:--")
    }

    @Test
    fun litScreen_showsTheSecondsAgain() {
        isAmbient = true
        show(timer(start = 0, end = 120_000))

        compose.mainClock.advanceTimeBy(5_050)
        change { isAmbient = false }

        assertTexts(5_200 to "1:55")
    }

    @Test
    fun newDates_showAtOnce() {
        val label = timer(start = 0, end = 3_000)
        show(label)
        assertTexts(10_000 to "0:00")

        change { label.attributes["TimerEnd"] = at(20_000) }

        assertTexts(10_100 to "0:10", 11_050 to "0:09")
    }

    @Test
    fun relativeDate_hasTheTwoLargestUnits() {
        val label = label("Date" to at(0), "DateStyle" to "Relative")
        show(label)

        assertTexts(0 to "0 sec", 48_050 to "48 sec", 143_050 to "2 min, 23 sec", 3_605_000 to "1 hr, 0 min", 86_700_000 to "1 day", 90_000_050 to "1 day, 1 hr")

        change { label.attributes["Date"] = at(90_000_000 + 143 * 60_000L) }
        assertTexts(90_000_100 to "2 hr, 23 min")
    }

    @Test
    fun offset_tellsBeforeFromAfter() {
        show(label("Date" to at(7_200_000), "DateStyle" to "Offset"))

        assertTexts(0 to "\u22122 hours", 1_050 to "\u22121 hour", 7_200_050 to "+0 seconds", 7_201_050 to "+1 second", 7_350_000 to "+2 minutes")
    }

    @Test
    fun timeAndDate_stay() {
        val label = label("Date" to at(0), "DateStyle" to "Time")
        show(label)
        assertText("6:00 PM")

        change { label.attributes["DateStyle"] = "Date" }

        assertTexts(100 to "November 24, 2026", 600_000 to "November 24, 2026")
    }

    @Test
    fun ring_emptiesByItself() {
        show(node("ProgressView").also { it.attributes += mapOf("TimerStart" to at(0), "TimerEnd" to at(100_000)) })

        assertEquals(1f, shownProgress())
        compose.mainClock.advanceTimeBy(25_100)
        assertEquals(0.75f, shownProgress())
        compose.mainClock.advanceTimeBy(100_000)
        assertEquals(0f, shownProgress())
    }

    // The indicators call only the first function that they get.
    @Test
    fun ring_thatShowedAValue_followsItsNewTimer() {
        val ring = node("ProgressView").also { it.attributes["Value"] = "0.5" }
        show(ring)
        compose.mainClock.advanceTimeBy(10_000)

        change {
            ring.attributes.remove("Value")
            ring.attributes += mapOf("TimerStart" to at(0), "TimerEnd" to at(100_000), "CountsDown" to "false")
        }
        compose.mainClock.advanceTimeBy(10_100)

        assertEquals(0.2f, shownProgress())
    }

    @Test
    fun hint_isSaidAfterTheTime() {
        show(timer(start = 0, end = 60_000).also { it.attributes["Hint"] = "Rest" })

        compose.onNodeWithContentDescription("1:00, Rest").assertIsDisplayed()
    }

    // Each at so many milliseconds after the start.
    private fun assertTexts(vararg texts: Pair<Long, String>) = texts.forEach { (time, text) ->
        compose.mainClock.advanceTimeBy(time - compose.mainClock.currentTime + firstTime)
        assertText(text)
    }

    private infix fun Int.to(text: String): Pair<Long, String> = Pair(toLong(), text)

    private fun assertText(text: String) {
        val shown = compose.onNode(hasTestTag("time")).fetchSemanticsNode().config[SemanticsProperties.Text]
        // ICU writes narrow spaces, too.
        assertEquals(text, shown.joinToString("") { it.text }.replace(Regex("\\h"), " "))
    }

    private fun shownProgress() = compose.onNode(SemanticsMatcher.keyIsDefined(SemanticsProperties.ProgressBarRangeInfo))
        .fetchSemanticsNode().config.getOrNull(SemanticsProperties.ProgressBarRangeInfo)?.current

    // Without waiting, a clock that a test moves itself draws the next frames before Compose has heard of the change.
    private fun change(action: () -> Unit) {
        compose.runOnIdle(action)
        compose.waitForIdle()
    }

    private var firstTime = 0L

    private fun show(control: UiNode) {
        val root = node("#root", node("NavigationStack", node("Page", control)))
        firstTime = compose.mainClock.currentTime
        compose.setContent {
            CompositionLocalProvider(
                LocalClock provides { NOW + compose.mainClock.currentTime - firstTime + sleptFor },
                LocalIsAmbient provides isAmbient,
                LocalAmbientUpdates provides ambientUpdates,
            ) {
                WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> })
            }
        }
    }

    private fun at(milliseconds: Long) = (NOW + milliseconds).toString()

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(vararg attributes: Pair<String, String>) = node("Label").also { it.attributes += attributes.toMap() + ("AutomationId" to "time") }

    private fun timer(start: Long, end: Long, countsDown: Boolean = true) =
        label("TimerStart" to at(start), "TimerEnd" to at(end), "CountsDown" to countsDown.toString())

    private companion object {
        val NOW = Instant.parse("2026-11-24T18:00:00Z").toEpochMilli()
    }
}
