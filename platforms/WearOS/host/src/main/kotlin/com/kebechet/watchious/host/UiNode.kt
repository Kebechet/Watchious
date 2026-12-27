package com.kebechet.watchious.host

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue

// Every field is Compose state, so a patch recomposes only the controls that read what it changed.
internal class UiNode(val id: Int, val type: String) {
    val attributes = mutableStateMapOf<String, String>()
    val events = mutableStateMapOf<String, Long>()
    val children = mutableStateListOf<UiNode>()
    var text by mutableStateOf<String?>(null)

    // The page has removed it, and it may still be fading out.
    var isRemoved = false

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
