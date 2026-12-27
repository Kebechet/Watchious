package com.kebechet.watchious.live

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.view.KeyEvent
import androidx.lifecycle.Lifecycle
import com.kebechet.watchious.host.WatchiousComposeHost
import java.io.File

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
        // Android creates an activity again with the intent of the first one, whose notification the app has already got.
        if (savedInstanceState == null) {
            receiveNotification(intent)
        }
        watch = LiveWatch(this, host)
        // A restarted app on the computer starts from an empty screen, which a new activity has.
        connection = LiveConnection(computer(), intent?.getStringExtra("watchious_route"), watchQuery(), File(cacheDir, "fonts"), host, watch) { runOnUiThread { recreate() } }
        watch.computer = connection
        host.setEventListener(connection)
        watch.follow(Lifecycle.State.CREATED)
        watch.start()
        connection.start()
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        val isFromNotification = receiveNotification(intent)
        if (!isFromNotification && intent.hasExtra(COMPUTER)) {
            setIntent(intent)
            recreate()
        }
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

    // Opened on the watch, by its icon or a notification, the live host goes on with the computer that it was last started with.
    private fun computer(): String {
        val preferences = getPreferences(MODE_PRIVATE)
        val url = intent?.getStringExtra(COMPUTER) ?: return preferences.getString(COMPUTER, null) ?: "http://localhost:5293"
        preferences.edit().putString(COMPUTER, url).apply()
        return url
    }

    // Opened from the recent apps, an activity gets the intent it was first opened with once more.
    private fun receiveNotification(intent: Intent?): Boolean {
        val isNew = intent != null && intent.flags and Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY == 0
        return isNew && LiveNotifications.receive(this, intent)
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

    // The computer is too far away to ask whether the app uses the press, so the watch never does anything with it.
    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        val button = LiveHardwareButtons.nameOf(event.keyCode) ?: return super.dispatchKeyEvent(event)
        if (event.action == KeyEvent.ACTION_DOWN && event.repeatCount == 0) {
            connection.sendHardwareButton(button)
        }
        return true
    }

    override fun onDestroy() {
        host.setEventListener(null)
        connection.stop()
        watch.stop()
        super.onDestroy()
    }

    private companion object {
        const val COMPUTER = "watchious_live"
    }
}
