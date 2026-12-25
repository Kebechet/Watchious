package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.ImageDecoder
import android.util.Base64
import android.util.Log
import android.util.LruCache
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.IntSize
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import java.io.IOException
import java.nio.ByteBuffer
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

// A picture from the web or from the page's own bytes. Only as many of its pixels are decoded as are shown.
internal data class PictureSource(
    val address: String,
    // In pixels of the screen, for the sides that the page gives.
    val width: Float?,
    val height: Float?,
    val aspect: String?,
    val screen: Size,
    val density: Float,
) {
    val isInPage: Boolean
        get() = address.startsWith("data:")

    fun decode(bytes: ByteArray): PicturePainter? = try {
        var own = Size.Zero
        val bitmap = ImageDecoder.decodeBitmap(ImageDecoder.createSource(ByteBuffer.wrap(bytes))) { decoder, info, _ ->
            own = Size(info.size.width.toFloat(), info.size.height.toFloat())
            val scale = scaleOf(own)
            decoder.setTargetSize(max(1, (own.width * scale).roundToInt()), max(1, (own.height * scale).roundToInt()))
            // A bitmap of the graphics chip can't be drawn on every canvas.
            decoder.allocator = ImageDecoder.ALLOCATOR_SOFTWARE
        }
        PicturePainter(bitmap, own * density)
    } catch (exception: IOException) {
        Log.w(LOG_TAG, "Not a picture: ${address.take(LOGGED_LENGTH)} ($exception)")
        null
    }

    // How many of its pixels are needed, up to 1.
    private fun scaleOf(picture: Size): Float {
        val largest = LARGEST_SIDE / max(picture.width, picture.height)
        if (aspect == "Center") {
            return min(1f, largest)
        }
        val across = min(width ?: screen.width, screen.width) / picture.width
        val down = min(height ?: screen.height, screen.height) / picture.height
        val shown = when {
            width == null && height == null -> minOf(density, across, down)
            height == null -> across
            width == null -> down
            aspect == "AspectFill" || aspect == "Fill" -> max(across, down)
            else -> min(across, down)
        }
        return minOf(1f, largest, shown)
    }

    companion object {
        private const val LARGEST_SIDE = 1024f
        private const val LOGGED_LENGTH = 100

        // The watch itself refuses http, unless the app allows it.
        fun isAddress(source: String): Boolean = source.startsWith("https://") || source.startsWith("http://") || source.startsWith("data:")
    }
}

// In the size of all of the picture's pixels, one dp for each, as an app's own image without a BaseSize.
internal class PicturePainter(val bitmap: Bitmap, override val intrinsicSize: Size) : Painter() {
    private val image: ImageBitmap = bitmap.asImageBitmap()
    private var alpha = 1f
    private var colorFilter: ColorFilter? = null

    override fun DrawScope.onDraw() {
        drawImage(image, dstSize = IntSize(size.width.roundToInt(), size.height.roundToInt()), alpha = alpha, colorFilter = colorFilter)
    }

    override fun applyAlpha(alpha: Float): Boolean {
        this.alpha = alpha
        return true
    }

    override fun applyColorFilter(colorFilter: ColorFilter?): Boolean {
        this.colorFilter = colorFilter
        return true
    }
}

// Null while there is none.
@Composable
internal fun rememberPicture(source: PictureSource): Painter? {
    if (source.isInPage) {
        return remember(source) {
            val bytes = try {
                Base64.decode(source.address.substringAfter(','), Base64.DEFAULT)
            } catch (exception: IllegalArgumentException) {
                Log.w(LOG_TAG, "Not the bytes of a picture: $exception")
                null
            }
            bytes?.let { source.decode(it) }
        }
    }

    val loader = ImageLoader.of(LocalContext.current)
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    var picture by remember(source) { mutableStateOf<Painter?>(pictures.get(source)) }
    LaunchedEffect(source) {
        // Again when the app comes back: a watch is often without a connection for a while.
        lifecycle.repeatOnLifecycle(Lifecycle.State.STARTED) {
            if (picture == null) {
                picture = loader.load(source.address)?.let { bytes -> withContext(Dispatchers.Default) { source.decode(bytes) } }
                    ?.also { pictures.put(source, it) }
            }
        }
    }
    return picture
}

// Decoded, for a row that is scrolled back onto the screen.
private val pictures = object : LruCache<PictureSource, PicturePainter>(8 * 1024 * 1024) {
    override fun sizeOf(key: PictureSource, value: PicturePainter): Int = value.bitmap.allocationByteCount
}
