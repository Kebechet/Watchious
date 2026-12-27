package com.kebechet.watchious.live

import android.net.Uri
import android.util.Log
import com.kebechet.watchious.host.AppFonts
import com.kebechet.watchious.host.AppImage
import com.kebechet.watchious.host.AppImages
import com.kebechet.watchious.host.WatchiousComposeHost
import com.kebechet.watchious.host.WatchiousEventListener
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.thread
import kotlin.concurrent.withLock

private const val LOG_TAG = "WatchiousLive"
private const val PATCH_BATCH: Int = 1
private const val JSON: Int = 2
private const val HEADER_BYTES = 1 + 8 + 4
// PreviewImages.WidthHeader
private const val IMAGE_WIDTH = "Watchious-Width"
// Quick while the developer starts the app again.
private const val QUICK_RETRIES = 10
private const val QUICK_RETRY_SECONDS = 2L
private const val RETRY_SECONDS = 15L

// Watchious.Preview's live protocol (WatchiousLive.cs) over plain HTTP: a session per run of the app, its messages by
// long polling, and the host's events and confirmations posted back in their order.
internal class LiveConnection(
    private val baseUrl: String,
    private val route: String?,
    // The computer has no watch, so the app's IDeviceDisplay and IDeviceInfo describe this one.
    private val watchQuery: String,
    private val fontFolder: File,
    private val host: WatchiousComposeHost,
    private val watch: LiveWatch,
    private val onAppRestarted: () -> Unit,
) : WatchiousEventListener {
    private val sender = Executors.newSingleThreadExecutor()
    @Volatile private var session: String? = null
    @Volatile private var isStopped = false
    // What the computer knows of the watch. Only by the sender, as the poller waits for it when a session starts.
    private var sentSettings = emptyMap<String, String>()
    // Not yet sent, by the sensor's name.
    private val readings = ConcurrentHashMap<String, DoubleArray>()
    private val isReadingWaiting = AtomicBoolean()
    private var hasShownPatches = false
    // The last message of the session this host got, which the next request confirms.
    private var lastSequence = 0L
    private var poller: Thread? = null
    private val retryLock = ReentrantLock()
    private val retryNow = retryLock.newCondition()
    private var isOnScreen = false
    private var failures = 0
    private val onInboxAdded = ::deliverInbox

    fun start() {
        LiveInbox.onAdded = onInboxAdded
        poller = thread(name = "watchious-live") { poll() }
    }

    fun stop() {
        isStopped = true
        if (LiveInbox.onAdded === onInboxAdded) {
            LiveInbox.onAdded = null
        }
        poller?.interrupt()
        val ending = session
        sender.execute {
            if (ending != null) {
                runCatching { request("POST", "/live/stop?session=$ending", null) }
            }
        }
        sender.shutdown()
    }

    fun setOnScreen(isOnScreen: Boolean) {
        retryLock.withLock {
            this.isOnScreen = isOnScreen
            if (isOnScreen) {
                failures = 0
                retryNow.signalAll()
            }
        }
    }

    override fun onEvent(eventHandlerId: Long, eventName: String, value: String?) {
        val message = JSONObject()
            .put("id", eventHandlerId)
            .put("name", eventName)
            .put("value", value ?: JSONObject.NULL)
        send(message.toString())
    }

    override fun onPatchesApplied() {
        send("{\"applied\":true}")
    }

    override fun onPatchesFailed(error: String) {
        send(JSONObject().put("failed", error).toString())
    }

    // Only what has changed, as a battery's broadcast, say, often tells nothing new. Callable from any thread.
    fun sendWatchSettings() {
        val id = session ?: return
        if (isStopped) {
            return
        }
        sender.execute {
            val settings = watch.settings()
            val changed = settings.filter { (name, value) -> sentSettings[name] != value }
            // A session that started meanwhile has them all.
            if (changed.isNotEmpty() && id == session) {
                sentSettings = settings
                post(id, JSONObject().put("settings", JSONObject(changed)).toString())
            }
        }
    }

    // {"watch": {...}}, as LiveWatch.cs reads it. Callable from any thread.
    fun sendFromWatch(message: JSONObject) = send(JSONObject().put("watch", message).toString())

    fun sendHardwareButton(name: String) = send(JSONObject().put("button", name).toString())

    // Sensors read more often than the computer can be told, so it gets the latest of each. Callable from any thread.
    fun sendReading(sensor: String, values: DoubleArray) {
        readings[sensor] = values
        val id = session ?: return
        if (isStopped || !isReadingWaiting.compareAndSet(false, true)) {
            return
        }
        sender.execute {
            isReadingWaiting.set(false)
            val latest = JSONObject()
            readings.keys.forEach { name -> readings.remove(name)?.let { latest.put(name, JSONArray(it)) } }
            post(id, JSONObject().put("watch", JSONObject().put("readings", latest)).toString())
        }
    }

    private fun poll() {
        while (!isStopped) {
            try {
                val id = session ?: startSession()
                deliverInbox()
                val answer = request("GET", "/live/messages?session=$id&ack=$lastSequence", null)
                retryLock.withLock { failures = 0 }
                if (answer == null) {
                    // The computer no longer knows the session: its app was restarted, or this host was away too long.
                    session = null
                    if (hasShownPatches) {
                        onAppRestarted()
                        return
                    }
                    continue
                }
                readMessages(answer)
            } catch (exception: IOException) {
                Log.w(LOG_TAG, "The computer at $baseUrl can't be reached (dotnet run -f net10.0 -- --live): ${exception.message}")
                waitBeforeRetry()
            }
        }
    }

    private fun loadImages(): AppImages {
        val names = JSONArray(request("GET", "/images", null)?.toString(Charsets.UTF_8) ?: "[]")
        val images = mutableMapOf<String, AppImage>()
        for (index in 0 until names.length()) {
            val name = names.getString(index)
            val image = request("GET", "/images/$name", null) { AppImage(it.readAnswer(), it.getHeaderField(IMAGE_WIDTH)?.toFloatOrNull()) }
            if (image != null) {
                images[name] = image
            }
        }
        return AppImages(images)
    }

    private fun loadFonts(): Map<String, File> {
        val names = JSONArray(request("GET", "/fonts", null)?.toString(Charsets.UTF_8) ?: "[]")
        val fonts = mutableMapOf<String, File>()
        for (index in 0 until names.length()) {
            val name = names.getString(index)
            val bytes = request("GET", "/fonts/${Uri.encode(name)}", null) ?: continue
            // Android reads a font from its file while texts are drawn with it, so a file is never written again.
            val file = File(fontFolder, UUID.nameUUIDFromBytes(bytes).toString())
            if (file.length() != bytes.size.toLong()) {
                fontFolder.mkdirs()
                file.writeBytes(bytes)
            }
            fonts[name] = file
        }
        return fonts
    }

    private fun startSession(): String {
        // Before the app draws its first page: rows that grow when their images arrive would move the page.
        AppImages.source = loadImages()
        AppFonts.files = loadFonts()
        val settings = watch.settings()
        val start = JSONObject().put("device", watch.describe()).put("settings", JSONObject(settings)).put("features", JSONArray(watch.features()))
        val id = request("POST", "/live/start?platform=wearos&$watchQuery", start.toString())?.toString(Charsets.UTF_8)
            ?: throw IOException("The computer didn't start a session.")
        lastSequence = 0
        session = id
        sender.execute { sentSettings = settings }
        // What has changed since they were read.
        sendWatchSettings()
        if (route != null) {
            send(JSONObject().put("route", route).toString())
        }
        return id
    }

    // Each message is a kind byte, its little-endian sequence number and length, and its bytes. The computer sends again
    // what this host hasn't confirmed, as an answer can be lost on the way, so a message seen before is skipped.
    private fun readMessages(answer: ByteArray) {
        val buffer = ByteBuffer.wrap(answer).order(ByteOrder.LITTLE_ENDIAN)
        while (buffer.remaining() >= HEADER_BYTES) {
            val kind = buffer.get().toInt()
            val sequence = buffer.long
            val length = buffer.int
            if (length < 0 || length > buffer.remaining()) {
                Log.e(LOG_TAG, "A message from the computer is cut short; the computer sends it again.")
                return
            }
            val bytes = ByteArray(length)
            buffer.get(bytes)
            if (sequence <= lastSequence) {
                continue
            }
            lastSequence = sequence
            when (kind) {
                PATCH_BATCH -> {
                    hasShownPatches = true
                    host.render(bytes)
                }
                JSON -> receive(bytes.toString(Charsets.UTF_8))
            }
        }
    }

    // {"call": "haptics.play", "arguments": {...}} for the watch, or the app's error, {"error": "..."}.
    private fun receive(text: String) {
        val message = runCatching { JSONObject(text) }.getOrDefault(JSONObject())
        if (message.has("call")) {
            watch.call(message.getString("call"), message.optLong("id"), message.optJSONObject("arguments") ?: JSONObject())
            return
        }
        val error = message.optString("error", text)
        Log.e(LOG_TAG, error)
        host.showError(error)
    }

    private fun send(json: String) {
        val id = session ?: return
        if (isStopped) {
            return
        }
        sender.execute { post(id, json) }
    }

    private fun deliverInbox() {
        if (!isStopped) {
            sender.execute { LiveInbox.deliver { message -> session?.let { post(it, message) } ?: false } }
        }
    }

    // Whether the app got it.
    private fun post(session: String, json: String): Boolean {
        try {
            return request("POST", "/live/events?session=$session", json) != null
        } catch (exception: IOException) {
            Log.w(LOG_TAG, "An event didn't reach the computer: ${exception.message}")
            return false
        }
    }

    // The response's bytes, or null when the session is unknown (404).
    private fun request(method: String, path: String, json: String?): ByteArray? = request(method, path, json) { it.readAnswer() }

    private fun <T> request(method: String, path: String, json: String?, read: (HttpURLConnection) -> T): T? {
        val connection = URL(baseUrl.trimEnd('/') + path).openConnection() as HttpURLConnection
        try {
            connection.requestMethod = method
            connection.connectTimeout = 5000
            // Longer than the 20 s the computer holds a request for messages open.
            connection.readTimeout = 40000
            if (json != null) {
                connection.doOutput = true
                connection.setRequestProperty("Content-Type", "application/json")
                connection.outputStream.use { it.write(json.toByteArray(Charsets.UTF_8)) }
            } else if (method == "POST") {
                connection.setFixedLengthStreamingMode(0)
            }
            val status = connection.responseCode
            if (status == HttpURLConnection.HTTP_NOT_FOUND) {
                return null
            }
            if (status == HttpURLConnection.HTTP_FORBIDDEN) {
                throw IOException("it refused the token: start this app with the one it printed (-p:WatchiousLiveToken)")
            }
            if (status !in 200..299) {
                throw IOException("HTTP $status for $path")
            }
            return read(connection)
        } finally {
            connection.disconnect()
        }
    }

    private fun HttpURLConnection.readAnswer(): ByteArray = inputStream.use { it.readBytes() }

    // A try that fails holds up adb on the computer: its server connects to the port of adb reverse on its only main thread, which
    // takes two seconds on Windows when nothing listens there. So a live host that was left open must not go on like at the start.
    private fun waitBeforeRetry() {
        try {
            retryLock.withLock {
                failures++
                if (isOnScreen) {
                    retryNow.await(if (failures <= QUICK_RETRIES) QUICK_RETRY_SECONDS else RETRY_SECONDS, TimeUnit.SECONDS)
                }
                while (!isOnScreen) {
                    retryNow.await()
                }
            }
        } catch (_: InterruptedException) {
            isStopped = true
        }
    }
}
