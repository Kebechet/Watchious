package com.kebechet.watchious.host

import java.io.File
import java.net.JarURLConnection
import org.junit.Assert.assertEquals
import org.junit.Test

// The build warns about a MaterialIcon that Compose doesn't have (MaterialIconAnalyzer in C#), by a list of the names it has.
class MaterialIconNamesTest {
    @Test
    fun theBuildsListHasTheIconsOfCompose() {
        val names = listOf("androidx/compose/material/icons/rounded/", "androidx/compose/material/icons/automirrored/rounded/")
            .flatMap(::iconsIn)
            .toSortedSet()

        val list = File(System.getProperty("watchious.materialIcons")!!)
        val newList = File(System.getProperty("watchious.screenshots.results")!!, list.name)
        newList.parentFile!!.mkdirs()
        newList.writeText(names.joinToString("\n", postfix = "\n"))
        assertEquals("Copy $newList to $list", names.toList(), list.readLines())
    }

    // Some are in the library material-icons-core, the others in material-icons-extended.
    private fun iconsIn(folder: String): List<String> {
        val icon = Regex(Regex.escape(folder) + "(\\w+)Kt\\.class")
        return javaClass.classLoader!!.getResources(folder).toList()
            .flatMap { (it.openConnection() as JarURLConnection).jarFile.entries().toList() }
            .mapNotNull { icon.matchEntire(it.name)?.groupValues?.get(1) }
    }
}
