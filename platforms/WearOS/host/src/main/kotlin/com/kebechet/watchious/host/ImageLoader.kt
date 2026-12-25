package com.kebechet.watchious.host

import android.content.Context
import android.util.Log
import java.io.ByteArrayOutputStream
import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.io.IOException
import java.io.InputStream
import java.net.HttpURLConnection
import java.net.URL
import java.nio.file.Files
import java.nio.file.StandardCopyOption
import java.security.MessageDigest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Deferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async

// Downloads the images that pages show from the web, and keeps them on the watch as long as the server says (Cache-Control). After that it
// asks the server whether they changed. Without a connection, an old one is better than none.
internal class ImageLoader(private val folder: File, private val now: () -> Long = System::currentTimeMillis) {
    // Not the page's own scope: an image that several of them wait for is downloaded once, also when one of them goes away.
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO.limitedParallelism(PARALLEL_DOWNLOADS))
    private val running = mutableMapOf<String, Deferred<ByteArray?>>()

    // Null when it can't be loaded, which is in the log.
    suspend fun load(address: String): ByteArray? {
        val download = synchronized(running) {
            running.getOrPut(address) {
                scope.async {
                    try {
                        loadNow(address)
                    } finally {
                        synchronized(running) { running.remove(address) }
                    }
                }
            }
        }
        return download.await()
    }

    private fun loadNow(address: String): ByteArray? {
        val file = File(folder, fileName(address))
        val saved = SavedImage.read(file)
        if (saved != null && now() < saved.freshUntil) {
            file.setLastModified(now())
            return saved.bytes
        }
        return try {
            download(address, file, saved)
        } catch (exception: Exception) {
            // Not only IOException: an address that makes no sense, which may come from a user, throws others.
            Log.w(LOG_TAG, "The image $address couldn't be loaded: $exception")
            saved?.bytes
        }
    }

    private fun download(address: String, file: File, saved: SavedImage?): ByteArray? {
        val connection = URL(address).openConnection() as HttpURLConnection
        try {
            connection.connectTimeout = CONNECT_TIMEOUT
            connection.readTimeout = READ_TIMEOUT
            // Else Android's own cache, which an app can turn on for all of its connections, answers too.
            connection.useCaches = false
            saved?.etag?.let { connection.setRequestProperty("If-None-Match", it) }
            saved?.lastModified?.let { connection.setRequestProperty("If-Modified-Since", it) }
            return when (val status = connection.responseCode) {
                HttpURLConnection.HTTP_OK -> {
                    val bytes = connection.inputStream.use { it.readAtMost(LARGEST_IMAGE) }
                    save(connection, file, bytes)
                    bytes
                }
                HttpURLConnection.HTTP_NOT_MODIFIED -> {
                    if (saved != null) {
                        save(connection, file, saved.bytes)
                    }
                    saved?.bytes
                }
                HttpURLConnection.HTTP_NOT_FOUND, HttpURLConnection.HTTP_GONE -> {
                    Log.w(LOG_TAG, "There is no image $address: the server answered with $status")
                    file.delete()
                    null
                }
                else -> throw IOException("the server answered with $status")
            }
        } finally {
            connection.disconnect()
        }
    }

    private fun save(connection: HttpURLConnection, file: File, bytes: ByteArray) {
        val cacheControl = connection.getHeaderField("Cache-Control").orEmpty().lowercase()
        if ("no-store" in cacheControl) {
            file.delete()
            return
        }
        val maxAge = when {
            "no-cache" in cacheControl -> 0
            else -> MAX_AGE.find(cacheControl)?.groupValues?.get(1)?.toLongOrNull() ?: DEFAULT_MAX_AGE
        }
        val image = SavedImage(now() + maxAge * 1000, connection.getHeaderField("ETag"), connection.getHeaderField("Last-Modified"), bytes)
        try {
            folder.mkdirs()
            image.write(file)
            file.setLastModified(now())
            deleteOldest()
        } catch (exception: IOException) {
            Log.w(LOG_TAG, "An image couldn't be kept on the watch: $exception")
        }
    }

    private fun deleteOldest() {
        val files = folder.listFiles().orEmpty().sortedByDescending { it.lastModified() }
        var size = 0L
        for (file in files) {
            size += file.length()
            if (size > LARGEST_FOLDER) {
                file.delete()
            }
        }
    }

    private class SavedImage(val freshUntil: Long, val etag: String?, val lastModified: String?, val bytes: ByteArray) {
        // Under another name first: a half-written file would be taken for the image.
        fun write(file: File) {
            val temporary = File.createTempFile("image", null, file.parentFile)
            DataOutputStream(temporary.outputStream().buffered()).use {
                it.writeLong(freshUntil)
                it.writeUTF(etag.orEmpty())
                it.writeUTF(lastModified.orEmpty())
                it.write(bytes)
            }
            Files.move(temporary.toPath(), file.toPath(), StandardCopyOption.REPLACE_EXISTING)
        }

        companion object {
            fun read(file: File): SavedImage? {
                if (!file.exists()) {
                    return null
                }
                return try {
                    DataInputStream(file.inputStream().buffered()).use {
                        SavedImage(it.readLong(), it.readUTF().ifEmpty { null }, it.readUTF().ifEmpty { null }, it.readBytes())
                    }
                } catch (exception: IOException) {
                    Log.w(LOG_TAG, "An image that was kept on the watch can't be read: $exception")
                    null
                }
            }
        }
    }

    companion object {
        private var shared: ImageLoader? = null

        @Synchronized
        fun of(context: Context): ImageLoader = shared ?: ImageLoader(File(context.cacheDir, "watchious-images")).also { shared = it }

        private const val PARALLEL_DOWNLOADS = 4
        private const val CONNECT_TIMEOUT = 15_000
        private const val READ_TIMEOUT = 30_000
        private const val LARGEST_IMAGE = 10 * 1024 * 1024
        private const val LARGEST_FOLDER = 64L * 1024 * 1024

        // In seconds, for a server that says nothing.
        private const val DEFAULT_MAX_AGE = 3600L
        private val MAX_AGE = Regex("""max-age\s*=\s*"?(\d+)""")

        private fun fileName(address: String): String =
            MessageDigest.getInstance("SHA-256").digest(address.toByteArray()).joinToString("") { "%02x".format(it) }

        private fun InputStream.readAtMost(size: Int): ByteArray {
            val bytes = ByteArrayOutputStream()
            val buffer = ByteArray(16 * 1024)
            while (true) {
                val count = read(buffer)
                if (count < 0) {
                    return bytes.toByteArray()
                }
                bytes.write(buffer, 0, count)
                if (bytes.size() > size) {
                    throw IOException("it has more than ${size / 1024 / 1024} MB")
                }
            }
        }
    }
}
