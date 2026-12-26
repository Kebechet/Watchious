package com.kebechet.watchious.host

import android.graphics.ImageDecoder
import android.util.Log
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.platform.LocalDensity
import java.io.IOException
import java.nio.ByteBuffer

// The app's images by their names, when they aren't in this APK: live mode's live host is built once for every app, and gets them from
// the computer.
class AppImages(private val images: Map<String, AppImage>) {
    // Decoded at once, as an app's drawables are.
    @Composable
    internal fun rememberPicture(name: String): Painter? {
        val density = LocalDensity.current.density
        return remember(this, name, density) { images[name]?.let { decode(name, it, density) } }
    }

    private fun decode(name: String, image: AppImage, density: Float): Painter? = try {
        val bitmap = ImageDecoder.decodeBitmap(ImageDecoder.createSource(ByteBuffer.wrap(image.bytes))) { decoder, _, _ ->
            // A bitmap of the graphics chip can't be drawn on every canvas.
            decoder.allocator = ImageDecoder.ALLOCATOR_SOFTWARE
        }
        val width = image.width ?: bitmap.width.toFloat()
        PicturePainter(bitmap, Size(width, width * bitmap.height / bitmap.width) * density)
    } catch (exception: IOException) {
        Log.w(LOG_TAG, "The app's image $name can't be read: $exception")
        null
    }

    companion object {
        // Null in an app, whose images are its drawables.
        @Volatile var source: AppImages? = null
    }
}

// The width is the one that the image is shown at, in dp. Without one it has a dp for each pixel, as Android shows such a drawable.
class AppImage(val bytes: ByteArray, val width: Float?)
