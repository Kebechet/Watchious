package com.kebechet.watchious.host

import com.sun.net.httpserver.HttpExchange
import com.sun.net.httpserver.HttpServer
import java.net.InetAddress
import java.net.InetSocketAddress
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36])
class ImageLoaderTest {
    @get:Rule
    val folder = TemporaryFolder()

    private val server = HttpServer.create(InetSocketAddress(InetAddress.getLoopbackAddress(), 0), 0)
    private val threads = Executors.newCachedThreadPool()
    private val requests = mutableListOf<String?>()
    private var now = 1_000_000L
    private var answer: (HttpExchange) -> Unit = { it.reply(200, PICTURE, "Cache-Control" to "max-age=60", "ETag" to "\"1\"") }

    private val address
        get() = "http://${server.address.hostString}:${server.address.port}/photo.png"

    @Before
    fun start() {
        server.executor = threads
        server.createContext("/") {
            synchronized(requests) { requests += it.requestHeaders.getFirst("If-None-Match") }
            answer(it)
        }
        server.start()
    }

    @After
    fun stop() {
        server.stop(0)
        threads.shutdownNow()
    }

    @Test
    fun anImageIsKeptAsLongAsTheServerSays() {
        load()
        now += 59_000

        // A new loader, as after the app has started again.
        assertArrayEquals(PICTURE, load())

        assertEquals(listOf<String?>(null), requests)
    }

    @Test
    fun afterThatTheServerIsAskedWhetherItChanged() {
        load()
        now += 61_000
        answer = { it.reply(304, null, "Cache-Control" to "max-age=60") }

        assertArrayEquals(PICTURE, load())
        assertArrayEquals(PICTURE, load())

        assertEquals(listOf(null, "\"1\""), requests)
    }

    @Test
    fun aChangedImageReplacesTheOldOne() {
        load()
        now += 61_000
        answer = { it.reply(200, OTHER_PICTURE) }

        assertArrayEquals(OTHER_PICTURE, load())
        assertArrayEquals(OTHER_PICTURE, load())

        assertEquals(2, requests.size)
    }

    @Test
    fun withoutAConnectionTheOldImageShows() {
        load()
        now += 61_000
        val address = address
        server.stop(0)

        assertArrayEquals(PICTURE, load(address))
    }

    @Test
    fun anErrorOfTheServerKeepsTheOldImageButAMissingOneIsGone() {
        load()
        now += 61_000
        answer = { it.reply(500, null) }
        assertArrayEquals(PICTURE, load())

        answer = { it.reply(404, null) }
        assertNull(load())
        answer = { it.reply(500, null) }
        assertNull(load())
    }

    @Test
    fun anAddressThatMakesNoSenseIsNoImage() {
        assertNull(load("http://localhost:99999/photo.png"))
        assertNull(load("https://"))
    }

    @Test
    fun noStoreIsNotKept() {
        answer = { it.reply(200, PICTURE, "Cache-Control" to "no-store") }

        assertArrayEquals(PICTURE, load())

        assertEquals(emptyList<String>(), folder.root.list().orEmpty().toList())
    }

    @Test
    fun severalWaitForOneDownload() {
        val isAnswered = CountDownLatch(1)
        answer = {
            isAnswered.await(10, TimeUnit.SECONDS)
            it.reply(200, PICTURE)
        }
        val loader = ImageLoader(folder.root) { now }

        val images = runBlocking {
            val all = List(5) { async(Dispatchers.Default) { loader.load(address) } }
            while (synchronized(requests) { requests.isEmpty() }) {
                delay(10)
            }
            isAnswered.countDown()
            all.awaitAll()
        }

        images.forEach { assertArrayEquals(PICTURE, it) }
        assertEquals(1, requests.size)
    }

    private fun load(from: String = address): ByteArray? = runBlocking { ImageLoader(folder.root) { now }.load(from) }

    private fun HttpExchange.reply(status: Int, body: ByteArray?, vararg headers: Pair<String, String>) {
        headers.forEach { (name, value) -> responseHeaders.add(name, value) }
        sendResponseHeaders(status, body?.size?.toLong() ?: -1)
        body?.let { responseBody.write(it) }
        close()
    }

    private companion object {
        val PICTURE = byteArrayOf(1, 2, 3)
        val OTHER_PICTURE = byteArrayOf(4, 5)
    }
}
