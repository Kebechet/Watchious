package com.kebechet.watchious.glance

import org.json.JSONArray
import org.json.JSONObject
import java.time.Instant

// What a card shows from a moment on: GlanceDataCard of GlanceCardData.cs, which C# has written.
internal class CardEntry private constructor(json: JSONObject) {
    // Null for one that has always been shown.
    val start: Instant? = GlanceJson.readTime(json, "start")
    val title = GlanceText(json.getJSONObject("title"))
    val body: GlanceText? = GlanceJson.readText(json, "body")
    val value: Double? = GlanceJson.readNumber(json, "value")
    private val from = json.optDouble("from", 0.0)
    private val through = json.optDouble("through", 1.0)
    val valueText: GlanceText? = GlanceJson.readText(json, "valueText")
    val icon: GlanceIcon? = GlanceIcon.read(json)
    val rows = json.optJSONArray("rows").map(::Row)
    val buttons = json.optJSONArray("buttons").map(::Button)
    val description: String? = GlanceJson.readString(json, "description")
    val route: String? = GlanceJson.readString(json, "route")

    // How much of the ring is full.
    val progress = (((value ?: from) - from) / (through - from)).coerceIn(0.0, 1.0).toFloat()

    class Row(json: JSONObject) {
        val text = GlanceText(json.getJSONObject("text"))
        val value: GlanceText? = GlanceJson.readText(json, "value")
        val icon: GlanceIcon? = GlanceIcon.read(json)
    }

    class Button(json: JSONObject) {
        val text: String = json.getString("text")
        val route: String = json.getString("route")
        val icon: GlanceIcon? = GlanceIcon.read(json)
    }

    companion object {
        // In the order of their starts.
        fun readAll(data: String) = JSONObject(data).getJSONArray("entries").map(::CardEntry)
    }
}

private fun <T> JSONArray?.map(read: (JSONObject) -> T): List<T> =
    if (this == null) emptyList() else List(length()) { read(getJSONObject(it)) }
