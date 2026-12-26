package com.kebechet.watchious.host

import androidx.compose.foundation.layout.heightIn
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.unit.dp

// Whether what a page without a List or ScrollView shows needs more height than the screen has, on a small watch, with the largest text of its
// settings or in a language with longer words. The page then scrolls, as if its content were in a ScrollView: otherwise its last controls would be
// off the screen.
internal class PageHeight(isTooSmall: Boolean = false, var available: Int = 0) {
    var isTooSmall by mutableStateOf(isTooSmall)
        private set

    // The least height of the content that was tried without scrolling, and needed more there: its rows get less of a round screen's width near
    // the top and bottom, and so more lines. Without it the page would change between the two forever.
    private var leastTried = Int.MAX_VALUE
    private var tried = Int.MAX_VALUE

    fun needsMore() {
        leastTried = minOf(leastTried, tried)
        isTooSmall = true
    }

    // The height that the content has where the page scrolls.
    fun hasScrolled(height: Int) {
        if (height < leastTried && height <= available) {
            tried = height
            isTooSmall = false
        }
    }

    // A chart or a photo that takes all the height it can get: where the page scrolls, that has no end.
    val pictureHeight: Modifier
        @Composable get() = if (isTooSmall) Modifier.heightIn(max = LocalConfiguration.current.screenHeightDp.dp * LARGEST_PICTURE) else Modifier

    companion object {
        private const val LARGEST_PICTURE = 0.6f

        val Saver = Saver<PageHeight, List<Any>>({ listOf(it.isTooSmall, it.available) }, { PageHeight(it[0] as Boolean, it[1] as Int) })
    }
}

// Null within a List or ScrollView.
internal val LocalPageHeight = compositionLocalOf<PageHeight?> { null }

// Again after a change of the text size or the screen.
@Composable
internal fun rememberPageHeight(page: UiNode): PageHeight {
    val configuration = LocalConfiguration.current
    return rememberSaveable(page.id, configuration.fontScale, configuration.screenHeightDp, configuration.screenWidthDp, saver = PageHeight.Saver) { PageHeight() }
}
