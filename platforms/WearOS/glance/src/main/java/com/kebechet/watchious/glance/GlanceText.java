package com.kebechet.watchious.glance;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import org.json.JSONException;
import org.json.JSONObject;

import java.time.Instant;

// A text with {0} in the place of the time that is left until the end, or has passed since the start: GlanceDataText.cs.
final class GlanceText {
    @NonNull final String text;
    @Nullable final Instant end;
    @Nullable final Instant start;

    GlanceText(@NonNull JSONObject json) throws JSONException {
        text = json.getString("text");
        end = GlanceJson.readTime(json, "end");
        start = GlanceJson.readTime(json, "start");
    }

    boolean isTime() {
        return end != null || start != null;
    }
}
