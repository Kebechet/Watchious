package com.kebechet.watchious.host

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.Color
import java.io.File
import kotlin.math.abs
import org.junit.Assert.fail

// The pictures in tests/screenshots/wearos. WATCHIOUS_UPDATE_SCREENSHOTS=1 writes them again; else a picture that doesn't match
// is written to build/screenshots, with another one that shows where in red.
internal object Screenshots {
    private val references = File(System.getProperty("watchious.screenshots")!!)
    private val results = File(System.getProperty("watchious.screenshots.results")!!)
    private val isUpdate = System.getenv("WATCHIOUS_UPDATE_SCREENSHOTS") == "1"

    // The same text has slightly other edges on Windows, Linux and macOS.
    private const val COLOR_TOLERANCE = 48
    private const val DIFFERENT_PIXELS_ALLOWED = 20

    private const val GAP = 8

    fun compare(name: String, rows: List<List<Bitmap>>) {
        val actual = join(rows)
        val reference = File(references, "$name.png")
        val result = File(results, "$name.png").apply { delete() }
        val resultDifference = File(results, "$name-difference.png").apply { delete() }
        if (isUpdate) {
            actual.writeTo(reference)
            return
        }

        val expected = if (reference.exists()) BitmapFactory.decodeFile(reference.path) else null
        if (expected == null || expected.width != actual.width || expected.height != actual.height) {
            actual.writeTo(result)
            fail("$reference ${if (expected == null) "doesn't exist" else "has another size"}. $HOW_TO_UPDATE")
            return
        }

        val difference = actual.copy(Bitmap.Config.ARGB_8888, true)
        val count = markDifferences(expected, difference)
        println("$name: $count pixels differ")
        if (count > DIFFERENT_PIXELS_ALLOWED) {
            actual.writeTo(result)
            difference.writeTo(resultDifference)
            fail("$count pixels differ from $reference, see $results. $HOW_TO_UPDATE")
        }
    }

    private const val HOW_TO_UPDATE =
        "If it should look like this now, run the test with WATCHIOUS_UPDATE_SCREENSHOTS=1 and commit the picture."

    private fun join(rows: List<List<Bitmap>>): Bitmap {
        val width = rows.maxOf { row -> row.sumOf { it.width } + GAP * (row.size - 1) }
        val height = rows.sumOf { it.first().height } + GAP * (rows.size - 1)
        val sheet = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(sheet)
        canvas.drawColor(Color.GRAY)
        var top = 0f
        for (row in rows) {
            var left = 0f
            for (screen in row) {
                canvas.drawBitmap(screen, left, top, null)
                left += screen.width + GAP
            }
            top += row.first().height + GAP
        }
        return sheet
    }

    private fun markDifferences(expected: Bitmap, actual: Bitmap): Int {
        val size = expected.width * expected.height
        val before = IntArray(size).also { expected.getPixels(it, 0, expected.width, 0, 0, expected.width, expected.height) }
        val now = IntArray(size).also { actual.getPixels(it, 0, actual.width, 0, 0, actual.width, actual.height) }
        var count = 0
        for (index in 0 until size) {
            val isDifferent = listOf(16, 8, 0).any { shift ->
                abs((before[index] shr shift and 0xff) - (now[index] shr shift and 0xff)) > COLOR_TOLERANCE
            }
            if (isDifferent) {
                now[index] = Color.RED
                count++
            }
        }
        actual.setPixels(now, 0, actual.width, 0, 0, actual.width, actual.height)
        return count
    }

    private fun Bitmap.writeTo(file: File) {
        file.parentFile!!.mkdirs()
        file.outputStream().use { compress(Bitmap.CompressFormat.PNG, 100, it) }
    }
}
