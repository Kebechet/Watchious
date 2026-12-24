package com.kebechet.watchious.host

import android.content.Context
import android.provider.Settings
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.test.core.app.ApplicationProvider
import androidx.wear.compose.material3.ColorScheme
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36])
internal class ThemeTest {
    @get:Rule
    val compose = createComposeRule()

    private val context = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun withoutColors_isMaterialsOwn() {
        val scheme = scheme()

        val material = ColorScheme()
        assertEquals(material.primary, scheme.primary)
        assertEquals(material.primaryContainer, scheme.primaryContainer)
        assertEquals(material.surfaceContainer, scheme.surfaceContainer)
        assertEquals(material.onError, scheme.onError)
    }

    @Test
    fun darkPrimary_hasADarkerContainer() {
        val scheme = scheme("Primary" to "#202080FF", "OnPrimary" to "#FFFFFFFF")

        assertEquals(Color(0xFF202080), scheme.primary)
        assertEquals(Color.White, scheme.onPrimary)
        assertTrue(scheme.primaryContainer.luminance() < scheme.primary.luminance())
        assertTrue(scheme.onPrimaryContainer.luminance() > 0.8f)
    }

    @Test
    fun dynamicColor_isTheWatchFacesOnABlackPage() {
        Settings.Global.putInt(context.contentResolver, "dynamic_color_theme_enabled", 1)

        val scheme = scheme("Primary" to "#202080FF", "UseDynamicColor" to "true")

        assertEquals(Color(context.getColor(android.R.color.system_primary_fixed)), scheme.primary)
        assertEquals(Color.Black, scheme.background)
    }

    @Test
    fun dynamicColor_onAWatchWithoutIt_isTheTheme() {
        val scheme = scheme("Primary" to "#202080FF", "UseDynamicColor" to "true")

        assertEquals(Color(0xFF202080), scheme.primary)
    }

    private fun scheme(vararg attributes: Pair<String, String>): ColorScheme {
        val root = UiNode(0, "#root")
        root.children.add(UiNode(1, "NavigationStack").also { it.attributes.putAll(attributes) })
        lateinit var scheme: ColorScheme
        compose.setContent { scheme = appColorScheme(root) }
        compose.waitForIdle()
        return scheme
    }
}
