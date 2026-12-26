package com.kebechet.watchious.host

import java.io.File
import java.util.Base64

// The files in tests/golden: batches of patches from the C# renderer, and the tree a host must have after each. Their format is
// described in Watchious.Core.Tests' GoldenFile.cs, which writes them.
internal object Golden {
    private val folder = File(System.getProperty("watchious.golden")!!)

    val names: List<String> = folder.listFiles()!!.filter { it.extension == "golden" }.map { it.nameWithoutExtension }.sorted()

    fun read(name: String): List<GoldenBatch> = read(File(folder, "$name.golden"))

    fun read(file: File): List<GoldenBatch> {
        val batches = mutableListOf<GoldenBatch>()
        file.forEachLine { line ->
            when {
                line.startsWith("> ") -> batches += GoldenBatch(Base64.getDecoder().decode(line.drop(2)), mutableListOf())
                line.startsWith("| ") -> batches.last().tree += line.drop(2)
            }
        }
        return batches
    }
}

// Without a tree when a host must refuse it.
internal class GoldenBatch(val patches: ByteArray, val tree: MutableList<String>) {
    val isRefused: Boolean get() = tree.isEmpty()
}

internal fun UiNode.describe(indent: String = ""): List<String> {
    val line = buildString {
        append("$indent$id $type")
        text?.let { append(" ${it.quoted()}") }
        attributes.toSortedMap().forEach { (name, value) -> append(" $name=${value.quoted()}") }
        events.toSortedMap().forEach { (name, handler) -> append(" @$name=$handler") }
    }
    return listOf(line) + children.flatMap { it.describe("$indent  ") }
}

private fun String.quoted(): String =
    "\"" + replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t").replace("\"", "\\\"") + "\""
