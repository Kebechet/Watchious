package com.kebechet.watchious.live

import java.util.concurrent.ConcurrentLinkedQueue

// What the app on the computer must get even when no session runs as it comes, such as a tap on a notification that opens the live host:
// it waits for the next one, as long as this process lives.
internal object LiveInbox {
    private val messages = ConcurrentLinkedQueue<String>()

    // The running LiveConnection's.
    @Volatile var onAdded: (() -> Unit)? = null

    fun add(message: String) {
        messages += message
        onAdded?.invoke()
    }

    // In their order, until one doesn't reach the computer.
    fun deliver(post: (String) -> Boolean) {
        while (true) {
            val message = messages.peek() ?: return
            if (!post(message)) {
                return
            }
            messages.remove(message)
        }
    }
}
