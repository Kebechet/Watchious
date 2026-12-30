package androidx.wear.utils

// The Wear OS version that WearApiVersionHelper sees, null for Robolectric's own.
internal fun setWearApiVersion(platform: Int, incremental: Int) {
    WearApiVersionHelper.sTestApiVersion = object : WearApiVersionHelper.AbstractApiVersion() {
        override fun getPlatformApiLevel(): Int = platform

        override fun getIncrementalApiLevel(): Int = incremental
    }
}

internal fun resetWearApiVersion() {
    WearApiVersionHelper.sTestApiVersion = null
}
