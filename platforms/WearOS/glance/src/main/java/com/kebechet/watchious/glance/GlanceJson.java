package com.kebechet.watchious.glance;

import android.content.Context;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import org.json.JSONException;
import org.json.JSONObject;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.NoSuchFileException;
import java.time.Instant;

// Reads what C# has written for a complication or a card (GlanceFiles.cs).
final class GlanceJson {
    private GlanceJson() {
    }

    // Null before the app has run for the first time.
    @Nullable
    static String readFile(@NonNull Context context, @NonNull String kind, @NonNull String id) throws IOException {
        File file = new File(context.getNoBackupFilesDir(), "watchious/" + kind + "/" + id + ".json");
        try {
            return new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8);
        } catch (NoSuchFileException exception) {
            return null;
        }
    }

    @Nullable
    static GlanceText readText(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? new GlanceText(json.getJSONObject(name)) : null;
    }

    @Nullable
    static String readString(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? json.getString(name) : null;
    }

    @Nullable
    static Double readNumber(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? json.getDouble(name) : null;
    }

    @Nullable
    static Instant readTime(@NonNull JSONObject json, @NonNull String name) throws JSONException {
        return json.has(name) ? Instant.ofEpochMilli(json.getLong(name)) : null;
    }
}
