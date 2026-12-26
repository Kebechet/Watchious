package com.kebechet.watchious.live

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import androidx.lifecycle.Lifecycle
import com.kebechet.watchious.host.WatchiousComposeHost

// Live mode's host on Wear OS: the Compose host without .NET. The app's C# runs on a computer
// (dotnet run -f net10.0 -- --live), which sends its patches here and gets the taps back (LiveConnection).
// Kebechet.Watchious.Sdk ships it built (live/WearOS/watchious-live.apk), and dotnet build -t:WatchiousLive
// -f net10.0-android installs it, runs adb reverse tcp:5293 tcp:5293 and starts it with
// adb shell am start -S -n com.kebechet.watchious.live/.LiveActivity --es watchious_live http://localhost:5293/<token>
class LiveActivity : Activity() {
    private lateinit var host: WatchiousComposeHost
    private lateinit var connection: LiveConnection
    private lateinit var watch: LiveWatch

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        host = WatchiousComposeHost(this)
        setContentView(host.view)
        val url = intent?.getStringExtra("watchious_live") ?: "http://localhost:5293"
        watch = LiveWatch(this, host)
        // A restarted app on the computer starts from an empty screen, which a new activity has.
        connection = LiveConnection(url, intent?.getStringExtra("watchious_route"), watchQuery(), host, watch) { runOnUiThread { recreate() } }
        watch.computer = connection
        host.setEventListener(connection)
        watch.follow(Lifecycle.State.CREATED)
        watch.start()
        connection.start()
    }

    override fun onStart() {
        super.onStart()
        watch.follow(Lifecycle.State.STARTED)
        connection.setOnScreen(true)
    }

    override fun onResume() {
        super.onResume()
        watch.follow(Lifecycle.State.RESUMED)
    }

    override fun onPause() {
        watch.follow(Lifecycle.State.STARTED)
        super.onPause()
    }

    override fun onStop() {
        connection.setOnScreen(false)
        watch.follow(Lifecycle.State.CREATED)
        super.onStop()
    }

    // The computer has no watch, so the app runs there in this one's language and with its screen.
    private fun watchQuery(): String {
        val metrics = resources.displayMetrics
        val isRound = resources.configuration.isScreenRound
        val languages = resources.configuration.locales.toLanguageTags()
        return "languages=$languages&width=${metrics.widthPixels}&height=${metrics.heightPixels}&density=${metrics.density}&isRound=$isRound"
    }

    // Android 12L and older deliver the back button here; newer versions deliver it to the host itself.
    @Deprecated("Android 12L and older only.")
    override fun onBackPressed() {
        if (!host.handleBack()) {
            @Suppress("DEPRECATION")
            super.onBackPressed()
        }
    }

    @Deprecated("The way for an activity without androidx.activity.")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        host.handleActivityResult(requestCode, data)
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        watch.onPermissionsResult(requestCode, grantResults)
    }

    override fun onDestroy() {
        host.setEventListener(null)
        connection.stop()
        watch.stop()
        super.onDestroy()
    }
}
