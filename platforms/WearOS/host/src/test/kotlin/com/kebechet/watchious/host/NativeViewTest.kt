package com.kebechet.watchious.host

import android.content.pm.ApplicationInfo
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.DisposableEffect
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithTag
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performRotaryScrollInput
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.height
import androidx.test.core.app.ApplicationProvider
import androidx.wear.compose.material3.AppScaffold
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Text
import kotlin.math.sign
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class NativeViewTest {
    @get:Rule
    val compose = createComposeRule()

    private val events = mutableListOf<Triple<Long, String, String?>>()

    @Before
    fun registerViews() {
        registerMeter()
        if (WatchiousNativeViews["State"] == null) {
            WatchiousNativeViews.register("Wide") { Box(Modifier.fillMaxWidth().height(20.dp).testTag("wide")) }
            WatchiousNativeViews.register("State") { Text("enabled ${it.isEnabled}, ambient ${it.isAmbient}") }
            WatchiousNativeViews.register("Dial") { view ->
                DisposableEffect(Unit) {
                    starts++
                    onDispose { }
                }
                Box(view.crown { view.dispatch("turned", it.sign.toString()) }.fillMaxWidth().height(40.dp).testTag("dial"))
            }
        }
    }

    @Test
    fun aRegisteredViewShowsItsAttributesAndTheirChanges() {
        val node = nativeView("Meter", "Native.Text" to "142 bpm")
        show(node)

        compose.onNodeWithText("142 bpm").assertIsDisplayed()

        compose.runOnIdle { node.attributes["Native.Text"] = "143 bpm" }
        compose.onNodeWithText("143 bpm").assertIsDisplayed()
    }

    @Test
    fun itsEventReachesTheHandlerOfThePage() {
        val node = nativeView("Meter", "Native.Text" to "142 bpm")
        node.events["Native.changed"] = 7
        show(node)

        compose.onNodeWithText("142 bpm").performClick()

        assertEquals(listOf(Triple(7L, "Native.changed", "1")), events)
    }

    @Test
    fun anEventWithoutAHandlerDoesNothing() {
        show(nativeView("Meter", "Native.Text" to "142 bpm"))

        compose.onNodeWithText("142 bpm").performClick()

        assertEquals(emptyList<Any>(), events)
    }

    @Test
    fun itHasTheWidthThatThePageGivesIt() {
        show(nativeView("State", "WidthRequest" to "150"))

        compose.onNodeWithText("enabled true, ambient false").assertWidthIsEqualTo(150.dp)
    }

    @Test
    fun inAnHStackItGetsTheWidthThatIsLeft() {
        val label = UiNode(2, "Label").apply { attributes["WidthRequest"] = "60" }
        show(UiNode(3, "HStack").apply {
            attributes["Spacing"] = "4"
            children += listOf(label, nativeView("Wide"))
        })

        compose.onNodeWithTag("wide").assertWidthIsEqualTo((227 - 60 - 4).dp)
    }

    @Test
    fun itKnowsWhetherItIsEnabledAndTheScreenDimmed() {
        show(nativeView("State", "IsEnabled" to "false"), isAmbient = true)

        compose.onNodeWithText("enabled false, ambient true").assertIsDisplayed()
    }

    @Test
    fun itsPartsAreReadInTheirOrder_andEachHasItsOwnEvents() {
        val left = mark(11, "0.2").apply { events["Native.chosen"] = 5 }
        val right = mark(12, "0.8").apply { events["Native.chosen"] = 6 }
        val node = nativeView("Meter", "Native.Level" to "0.5").apply { children += listOf(left, right) }
        show(node)

        val marks = compose.onAllNodesWithTag("mark")
        marks.assertCountEquals(2)
        marks[1].performClick()
        assertEquals(listOf(Triple(6L, "Native.chosen", "1")), events)

        val before = marks[0].getUnclippedBoundsInRoot().left
        compose.runOnIdle { left.attributes["Native.Position"] = "0.5" }
        assertTrue(marks[0].getUnclippedBoundsInRoot().left > before)
        compose.runOnIdle { node.children -= left }
        marks.assertCountEquals(1)
    }

    @Test
    fun aPartOutsideOfANativeView_takesNoPlace() {
        showPage(mark(11, "0.2"), nativeView("Meter", "FillsScreen" to "true"))

        assertEquals(227.dp, meterHeight())
    }

    @Test
    fun anAppleWatchsOwnView_takesNoPlace() {
        showPage(UiNode(11, "Apple.NowPlayingView"), nativeView("Meter", "FillsScreen" to "true"))

        assertEquals(227.dp, meterHeight())
    }

    @Test
    fun aloneOnItsPage_itHasTheWholeScreen_andTheToolbarIsOverIt() {
        val page = showPage(nativeView("Meter", "FillsScreen" to "true"))
        assertEquals(227.dp, meterHeight())

        compose.runOnIdle { page.children += listOf(toolbarItem(21, "Less", "Bottom"), toolbarItem(22, "Save", null)) }

        assertEquals(227.dp, meterHeight())
        val less = compose.onNodeWithText("Less").assertIsDisplayed().getUnclippedBoundsInRoot()
        val save = compose.onNodeWithText("Save").assertIsDisplayed().getUnclippedBoundsInRoot()
        assertTrue("$less, $save", less.bottom < save.top)
        compose.onNodeWithText("Less").performClick()
        assertEquals(listOf(Triple(21L, "click", null)), events)
    }

    @Test
    fun aToolbarItemThatComes_doesNotStartItAgain() {
        starts = 0
        val page = showPage(nativeView("Dial", "FillsScreen" to "true"))

        compose.runOnIdle { page.children += toolbarItem(22, "Save", null) }
        compose.onNodeWithText("Save").assertIsDisplayed()

        assertEquals(1, starts)
    }

    @Test
    fun besideAnotherControl_itHasOnlyItsPlace() {
        showPage(nativeView("Meter", "FillsScreen" to "true"), UiNode(3, "Label").apply { children += UiNode(4, UiNode.TEXT_TYPE).apply { text = "Battery" } })

        assertTrue(meterHeight() < 100.dp)
        compose.onNodeWithText("Battery").assertIsDisplayed()
    }

    @OptIn(ExperimentalTestApi::class)
    @Test
    fun theCrownTurnsAViewThatWantsIt() {
        val dial = nativeView("Dial").apply { events["Native.turned"] = 8 }
        showPage(dial)

        compose.onRoot().performRotaryScrollInput { rotateToScrollVertically(100f) }

        assertEquals(listOf(Triple(8L, "Native.turned", "1.0")), events)
    }

    @Test
    fun aViewThatNothingRegisteredIsAWarningInADebugBuild() {
        val application = ApplicationProvider.getApplicationContext<android.app.Application>()
        application.applicationInfo.flags = application.applicationInfo.flags or ApplicationInfo.FLAG_DEBUGGABLE
        show(nativeView("Missing"))

        compose.onNodeWithText("⚠️ Missing").assertIsDisplayed()
    }

    @Test
    fun aNameCanBeRegisteredOnce() {
        assertThrows(IllegalArgumentException::class.java) { WatchiousNativeViews.register("Meter") {} }
    }

    private fun nativeView(name: String, vararg attributes: Pair<String, String>) = UiNode(1, "NativeView").apply {
        this.attributes["ViewName"] = name
        this.attributes.putAll(attributes)
    }

    private fun mark(id: Int, position: String) = UiNode(id, "NativePart").apply {
        attributes["PartName"] = "Mark"
        attributes["Native.Position"] = position
    }

    private fun toolbarItem(id: Int, text: String, placement: String?) = UiNode(id, "ToolbarItem").apply {
        attributes["Text"] = text
        placement?.let { attributes["Placement"] = it }
        events["click"] = id.toLong()
    }

    // Of the Meter, which is clickable.
    private fun meterHeight(): Dp = compose.onNode(hasClickAction() and !hasText("Less") and !hasText("Save")).getUnclippedBoundsInRoot().height

    private fun showPage(vararg nodes: UiNode): UiNode {
        val page = UiNode(2, "Page").apply { children += nodes }
        compose.setContent {
            MaterialTheme { AppScaffold { ScreenContent(page, page.screenEdges(), { id, name, value -> events += Triple(id, name, value) }) } }
        }
        return page
    }

    private fun show(node: UiNode, isAmbient: Boolean = false) {
        compose.setContent {
            MaterialTheme {
                CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                    RenderNode(node, { id, name, value -> events += Triple(id, name, value) }, LayoutParent.COLUMN)
                }
            }
        }
    }

    private companion object {
        // The views stay registered for the other tests.
        var starts = 0
    }
}
