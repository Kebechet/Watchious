package com.kebechet.watchious.maps

import android.content.Context
import androidx.startup.Initializer
import com.kebechet.watchious.host.WatchiousNativeViews

class MapViewsInitializer : Initializer<Unit> {
    override fun create(context: Context) {
        WatchiousNativeViews.register("Watchious.Map") { WatchiousMap(it) }
    }

    override fun dependencies(): List<Class<out Initializer<*>>> = emptyList()
}
