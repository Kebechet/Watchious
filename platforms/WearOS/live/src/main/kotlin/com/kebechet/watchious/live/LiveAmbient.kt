package com.kebechet.watchious.live

import android.app.Activity
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import androidx.wear.ambient.AmbientLifecycleObserver
import com.kebechet.watchious.host.WatchiousComposeHost

// The dimmed always-on screen (WearOSAmbientMode.cs). Wear OS's observer needs a lifecycle, which a plain Activity doesn't have. Main
// thread, but for isAmbient.
internal class LiveAmbient(
    private val activity: Activity,
    private val host: WatchiousComposeHost,
    private val onChanged: () -> Unit,
) : LifecycleOwner, AmbientLifecycleObserver.AmbientLifecycleCallback {
    private val registry = LifecycleRegistry(this)
    private var isObserving = false

    @Volatile var isAmbient = false
        private set

    override val lifecycle: Lifecycle get() = registry

    fun follow(state: Lifecycle.State) {
        registry.currentState = state
    }

    // On Wear OS 5 and older the app then stays on the dimmed screen.
    fun observe() {
        if (!isObserving) {
            isObserving = true
            registry.addObserver(AmbientLifecycleObserver(activity, this))
        }
    }

    override fun onEnterAmbient(ambientDetails: AmbientLifecycleObserver.AmbientDetails) = change(true)

    override fun onExitAmbient() = change(false)

    override fun onUpdateAmbient() = host.updateAmbient()

    private fun change(isAmbient: Boolean) {
        this.isAmbient = isAmbient
        host.setAmbient(isAmbient)
        onChanged()
    }
}
