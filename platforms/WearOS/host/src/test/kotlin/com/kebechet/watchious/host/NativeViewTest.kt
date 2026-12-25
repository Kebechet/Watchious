package com.kebechet.watchious.host

import android.content.pm.ApplicationInfo
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertWidthIsEqualTo
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.unit.dp
import androidx.test.core.app.ApplicationProvider
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Text
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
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

    private fun show(node: UiNode, isAmbient: Boolean = false) {
        compose.setContent {
            MaterialTheme {
                CompositionLocalProvider(LocalIsAmbient provides isAmbient) {
                    RenderNode(node, { id, name, value -> events += Triple(id, name, value) }, LayoutParent.COLUMN)
                }
            }
        }
    }
}
