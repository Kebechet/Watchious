package com.kebechet.watchious.host

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.neverEqualPolicy
import androidx.compose.runtime.setValue
import androidx.compose.ui.layout.LayoutCoordinates

// Every field is Compose state, so a patch recomposes only the controls that read what it changed.
internal class UiNode(val id: Int, val type: String) {
    val attributes = mutableStateMapOf<String, String>()
    val events = mutableStateMapOf<String, Long>()
    val children = mutableStateListOf<UiNode>()
    var text by mutableStateOf<String?>(null)

    // The page has removed it, and it may still be fading out.
    var isRemoved = false

    var parent: UiNode? = null

    // Of a List, a ScrollView or a page: what it has to scroll to (Scrolling.kt).
    val scrollRequests = mutableStateListOf<ScrollRequest>()

    // While a ScrollView scrolls to it: where it is.
    var isScrollTarget by mutableStateOf(false)
    var coordinates by mutableStateOf<LayoutCoordinates?>(null, neverEqualPolicy())

    fun attribute(name: String): String? {
        onAttributeRead?.invoke(type, name)
        return attributes[name]
    }

    companion object {
        const val TEXT_TYPE = "#text"

        // Only a test sets it, to see that each control reads what C# sends it (HostCoverageTest).
        var onAttributeRead: ((type: String, name: String) -> Unit)? = null
    }
}
