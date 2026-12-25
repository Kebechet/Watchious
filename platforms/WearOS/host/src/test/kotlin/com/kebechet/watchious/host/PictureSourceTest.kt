package com.kebechet.watchious.host

import android.graphics.Bitmap
import androidx.compose.ui.geometry.Size
import java.io.ByteArrayOutputStream
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

// A photo of 1200 x 800 on a screen of 400 x 400 pixels, two for each dp.
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36])
@GraphicsMode(GraphicsMode.Mode.NATIVE)
class PictureSourceTest {
    @Test
    fun onlyThePixelsThatAreShownAreDecoded() {
        assertDecoded(400, 267)
        assertDecoded(120, 80, width = 120f)
        assertDecoded(300, 200, height = 200f)
        assertDecoded(100, 67, width = 100f, height = 100f)
        assertDecoded(150, 100, width = 100f, height = 100f, aspect = "AspectFill")
        assertDecoded(1024, 683, width = 100f, height = 100f, aspect = "Center")
    }

    @Test
    fun aPictureHasTheSizeOfAllOfItsPixels() {
        val picture = decode(width = 100f)

        assertEquals(Size(2400f, 1600f), picture?.intrinsicSize)
    }

    @Test
    fun somethingElseIsNoPicture() {
        assertNull(source().decode(byteArrayOf(1, 2, 3)))
    }

    private fun assertDecoded(expectedWidth: Int, expectedHeight: Int, width: Float? = null, height: Float? = null, aspect: String? = null) {
        val picture = decode(width, height, aspect)

        assertNotNull(picture)
        assertEquals("$expectedWidth x $expectedHeight", "${picture!!.bitmap.width} x ${picture.bitmap.height}")
    }

    private fun decode(width: Float? = null, height: Float? = null, aspect: String? = null): PicturePainter? {
        val photo = ByteArrayOutputStream()
        Bitmap.createBitmap(1200, 800, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.PNG, 100, photo)
        return source(width, height, aspect).decode(photo.toByteArray())
    }

    private fun source(width: Float? = null, height: Float? = null, aspect: String? = null) =
        PictureSource("https://watchious.invalid/photo.png", width, height, aspect, Size(400f, 400f), density = 2f)
}
