package com.kebechet.watchious.samples.nativeviews

import android.content.Context
import androidx.startup.Initializer
import com.kebechet.watchious.host.WatchiousNativeViews

class ChartViewsInitializer : Initializer<Unit> {
    override fun create(context: Context) {
        WatchiousNativeViews.register("LineChart") { LineChart(it) }
    }

    override fun dependencies(): List<Class<out Initializer<*>>> = emptyList()
}
