package com.kebechet.watchious.host

import java.io.File

// The fonts of the golden files and of the sample's pages, read as live mode's live host does: a library's unit tests have no assets.
internal fun useSampleFonts() {
    AppFonts.files = File(System.getProperty("watchious.fonts")!!).listFiles { file -> file.extension == "ttf" }!!.associateBy { it.name }
}
