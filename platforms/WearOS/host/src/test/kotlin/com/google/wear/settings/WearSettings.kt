package com.google.wear.settings

import android.content.Context

// Stands in for the class of the watch's own library wear-sdk, which Robolectric doesn't have. Wear Compose asks it.
@Suppress("unused")
internal object WearSettings {
    var hasStatusBar = false

    @JvmStatic
    fun isStatusBarEnabled(@Suppress("UNUSED_PARAMETER") context: Context): Boolean = hasStatusBar
}
