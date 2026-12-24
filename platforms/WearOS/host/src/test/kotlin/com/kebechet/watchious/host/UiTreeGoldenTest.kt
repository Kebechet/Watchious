package com.kebechet.watchious.host

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test
import org.junit.runner.RunWith
import org.junit.runners.Parameterized

@RunWith(Parameterized::class)
internal class UiTreeGoldenTest(private val name: String) {
    @Test
    fun becomesTheRecordedTree() {
        val tree = UiTree()
        Golden.read(name).forEachIndexed { index, batch ->
            if (batch.isRefused) {
                assertThrows("batch ${index + 1}", RuntimeException::class.java) { tree.apply(batch.patches) }
            } else {
                tree.apply(batch.patches)
                assertEquals("batch ${index + 1}", batch.tree.joinToString("\n"), tree.root.describe().joinToString("\n"))
            }
        }
    }

    companion object {
        @JvmStatic
        @Parameterized.Parameters(name = "{0}")
        fun names(): List<String> = Golden.names
    }
}
