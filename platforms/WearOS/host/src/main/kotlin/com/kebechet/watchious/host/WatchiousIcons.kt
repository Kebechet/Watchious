package com.kebechet.watchious.host

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.view.View
import androidx.compose.ui.graphics.asAndroidPath
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.VectorPath
import androidx.compose.ui.graphics.vector.toPath

/** The icons of the app's controls as pictures, for what other apps draw: the complications of Kebechet.Watchious.Glance. */
object WatchiousIcons {
    /**
     * A white icon on nothing, of the shared set or a Material icon, which wins as in the controls.
     *
     * @return null when there is no such icon, or none is asked for.
     */
    @JvmStatic
    fun draw(context: Context, icon: String?, materialIcon: String?, pixels: Int): Bitmap? {
        val vector = materialIcon?.let { materialIcon(it) } ?: icon?.let { watchiousIcon(it) } ?: return null
        return vector.draw(pixels, context.resources.configuration.layoutDirection == View.LAYOUT_DIRECTION_RTL)
    }

    private fun ImageVector.draw(pixels: Int, isRightToLeft: Boolean): Bitmap {
        val bitmap = Bitmap.createBitmap(pixels, pixels, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(bitmap)
        if (autoMirror && isRightToLeft) {
            canvas.scale(-1f, 1f, pixels / 2f, pixels / 2f)
        }
        canvas.scale(pixels / viewportWidth, pixels / viewportHeight)
        val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.WHITE }
        // A Material icon has no groups in it, and only fills.
        for (shape in root.filterIsInstance<VectorPath>()) {
            val path = shape.pathData.toPath().apply { fillType = shape.pathFillType }
            canvas.drawPath(path.asAndroidPath(), paint)
        }
        return bitmap
    }
}
