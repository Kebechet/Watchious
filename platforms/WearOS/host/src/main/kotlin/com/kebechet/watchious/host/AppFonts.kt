package com.kebechet.watchious.host

import android.content.Context
import android.graphics.Typeface
import android.util.Log
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.remember
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import java.io.File
import java.util.Optional
import java.util.concurrent.ConcurrentHashMap

// The app's own fonts (ConfigureFonts). Compose draws the bold and italic letters itself that a font doesn't have.
object AppFonts {
    // Live mode's fonts, by the names of their files: the live host is built once for every app, and gets them from the computer. Null in
    // an app, whose fonts are its assets.
    @Volatile
    var files: Map<String, File>? = null
        set(value) {
            field = value
            families.clear()
        }

    private val families = ConcurrentHashMap<String, Optional<FontFamily>>()

    // Null when the app has no such file, which is in the log.
    internal fun load(context: Context, file: String): FontFamily? = families.getOrPut(file) {
        val liveFiles = files
        val family = if (liveFiles == null) readAsset(context, "fonts/$file") else liveFiles[file]?.let(::readFile)
        if (family == null) {
            Log.w(LOG_TAG, "The app has no font $file that Android can read. The fonts of ConfigureFonts are in the project's Resources/Fonts.")
        }
        Optional.ofNullable(family)
    }.orElse(null)

    // Compose fails the whole page when it can't read a font, so each is tried before.
    private fun readAsset(context: Context, path: String): FontFamily? =
        tryToRead { Typeface.Builder(context.assets, path).build() }?.let { FontFamily(Font(path, context.assets)) }

    private fun readFile(file: File): FontFamily? = tryToRead { Typeface.Builder(file).build() }?.let { FontFamily(Font(file)) }

    private fun tryToRead(read: () -> Typeface?): Typeface? = runCatching(read).getOrNull()
}

// The app's fonts, whose names and files the NavigationStack has: "Inter=Inter-Regular.ttf", a line for each.
@Composable
internal fun appFontFiles(stack: UiNode?): Map<String, String> {
    val fonts = stack?.attribute("Fonts")
    return remember(fonts) { fonts.orEmpty().lines().filter { "=" in it }.associate { it.substringBeforeLast('=') to it.substringAfterLast('=') } }
}

internal val LocalAppFontFiles = compositionLocalOf { emptyMap<String, String>() }

@Composable
internal fun UiNode.fontFamily(): FontFamily? {
    return appFontFamily(attribute("FontFamily") ?: return null, type)
}

@Composable
internal fun appFontFamily(name: String, type: String): FontFamily? {
    val file = LocalAppFontFiles.current[name]
    if (file == null) {
        reportUnknownValue(name, "FontFamily", type)
        return null
    }
    return AppFonts.load(LocalContext.current, file)
}
