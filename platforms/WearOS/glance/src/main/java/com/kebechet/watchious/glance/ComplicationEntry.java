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
    @NonNull final Text text;
    @Nullable final Text title;
    @Nullable final Text longText;
    @Nullable final Double value;
    final double from;
    final double through;
    @Nullable final String icon;
    @Nullable final String materialIcon;
    @Nullable final String image;
    @Nullable final String description;
    @Nullable final String route;

    private ComplicationEntry(@NonNull JSONObject json) throws JSONException {
        start = readTime(json, "start");
        text = new Text(json.getJSONObject("text"));
        title = readText(json, "title");
        longText = readText(json, "longText");
        value = json.has("value") ? json.getDouble("value") : null;
        from = json.optDouble("from", 0);
        through = json.optDouble("through", 1);
        icon = readString(json, "icon");
        materialIcon = readString(json, "materialIcon");
        image = readString(json, "image");
        description = readString(json, "description");
        route = readString(json, "route");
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

    @Nullable
    private static Text readText(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? new Text(json.getJSONObject(name)) : null;
    }

    @Nullable
    private static String readString(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? json.getString(name) : null;
    }

    @Nullable
    private static Instant readTime(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? Instant.ofEpochMilli(json.getLong(name)) : null;
    }

    // With {0} in the place of the time that is left until the end, or has passed since the start.
    static final class Text {
        @NonNull final String text;
        @Nullable final Instant end;
        @Nullable final Instant start;

        private Text(@NonNull JSONObject json) throws JSONException {
            text = json.getString("text");
            end = readTime(json, "end");
            start = readTime(json, "start");
        }
    }
}
