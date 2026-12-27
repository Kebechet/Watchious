package com.kebechet.watchious.glance;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.time.Instant;
import java.util.ArrayList;
import java.util.List;

// What a complication shows from a moment on: ComplicationDataEntry of ComplicationData.cs, which C# has written.
final class ComplicationEntry {
    // Null for one that has always been shown.
    @Nullable final Instant start;
    @NonNull final GlanceText text;
    @Nullable final GlanceText title;
    @Nullable final GlanceText longText;
    @Nullable final Double value;
    final double from;
    final double through;
    @Nullable final GlanceIcon icon;
    @Nullable final String description;
    @Nullable final String route;

    private ComplicationEntry(@NonNull JSONObject json) throws JSONException {
        start = GlanceJson.readTime(json, "start");
        text = new GlanceText(json.getJSONObject("text"));
        title = GlanceJson.readText(json, "title");
        longText = GlanceJson.readText(json, "longText");
        value = GlanceJson.readNumber(json, "value");
        from = json.optDouble("from", 0);
        through = json.optDouble("through", 1);
        icon = GlanceIcon.read(json);
        description = GlanceJson.readString(json, "description");
        route = GlanceJson.readString(json, "route");
    }

    // In the order of their starts.
    @NonNull
    static List<ComplicationEntry> readAll(@NonNull String data) throws JSONException {
        JSONArray array = new JSONObject(data).getJSONArray("entries");
        List<ComplicationEntry> entries = new ArrayList<>();
        for (int i = 0; i < array.length(); i++) {
            entries.add(new ComplicationEntry(array.getJSONObject(i)));
        }
        return entries;
    }
}
