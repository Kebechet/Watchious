package com.kebechet.watchious.glance

import android.app.Application
import android.content.ComponentName
import android.content.Intent
import android.content.IntentFilter
import android.os.Looper
import androidx.test.core.app.ApplicationProvider
import androidx.wear.protolayout.DeviceParametersBuilders.DeviceParameters
import androidx.wear.protolayout.DeviceParametersBuilders.SCREEN_SHAPE_ROUND
import androidx.wear.protolayout.expression.VersionBuilders.VersionInfo
import androidx.wear.tiles.RequestBuilders.ResourcesRequest
import androidx.wear.tiles.RequestBuilders.TileRequest
import androidx.wear.tiles.testing.TestTileClient
import com.google.common.util.concurrent.ListenableFuture
import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36])
@GraphicsMode(GraphicsMode.Mode.NATIVE)
class WatchiousCardServiceTest {
    private val app = ApplicationProvider.getApplicationContext<Application>()
    private val client = TestTileClient(Card_today(), Runnable::run)

    @Before
    fun installTheApp() {
        val activity = ComponentName(app, "MainActivity")
        shadowOf(app.packageManager).addActivityIfNotPresent(activity)
        shadowOf(app.packageManager).addIntentFilterForActivity(activity, IntentFilter(Intent.ACTION_MAIN).apply { addCategory(Intent.CATEGORY_LAUNCHER) })
        shadowOf(app.packageManager).addServiceIfNotPresent(ComponentName(app, Card_today::class.java))
    }

    // Wear OS 3 and 6 have a renderer before 1.526, which asks for the pictures once more when it has the Tile.
    @Test
    fun olderWatch_getsThePicturesOfTheTile() {
        val card = """{"entries":[{"title":{"text":"Steps"},"icon":"Walk","body":{"text":"6,240"},"buttons":[{"text":"Week","icon":"Calendar","route":"/week"}]}]}"""
        File(app.noBackupFilesDir, "watchious/cards/today.json").apply { parentFile!!.mkdirs() }.writeText(card)
        val watch = DeviceParameters.Builder()
            .setScreenWidthDp(227).setScreenHeightDp(227).setScreenDensity(2f).setFontScale(1f).setScreenShape(SCREEN_SHAPE_ROUND)
            .setRendererSchemaVersion(VersionInfo.Builder().setMajor(1).setMinor(500).build())
            .build()

        val tile = client.requestTile(TileRequest.Builder().setDeviceConfiguration(watch).build()).await()
        val resources = client.requestTileResourcesAsync(
            ResourcesRequest.Builder().setVersion(tile.resourcesVersion).setDeviceConfiguration(watch).build()
        ).await()

        assertEquals(tile.resourcesVersion, resources.version)
        assertEquals(2, resources.idToImageMapping.size)
    }

    private fun <T> ListenableFuture<T>.await(): T {
        shadowOf(Looper.getMainLooper()).idle()
        assertTrue(isDone)
        return get()
    }
}
