package com.kebechet.watchious.glance;

import android.content.ComponentName;
import android.content.pm.PackageManager;
import android.os.RemoteException;
import android.util.Log;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.wear.watchface.complications.data.ComplicationData;
import androidx.wear.watchface.complications.data.ComplicationType;
import androidx.wear.watchface.complications.datasource.ComplicationDataSourceService;
import androidx.wear.watchface.complications.datasource.ComplicationRequest;

import org.json.JSONException;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.NoSuchFileException;
import java.time.Instant;

// Answers the watch faces that show a complication of the app, from what C# has written (WearOSComplicationSurface.cs). It has a
// process of its own, without .NET, so that a watch face never waits for the app or uses the battery for its start.
//
// Android tells data sources apart by their class, so the build writes a class for each of the app's complications, such as
// Complication_steps, with its label and its preview (WearOSComplicationFiles.cs in Watchious.Doctor).
public abstract class WatchiousComplicationService extends ComplicationDataSourceService {
    private static final String LOG_TAG = "Watchious";

    private final String id;

    protected WatchiousComplicationService(@NonNull String id) {
        this.id = id;
    }

    @Override
    public void onComplicationRequest(@NonNull ComplicationRequest request, @NonNull ComplicationRequestListener listener) {
        ComplicationAnswer answer = createAnswer(request.getComplicationType());
        try {
            String data = readData();
            if (data == null) {
                listener.onComplicationData(answer.createEmpty());
            } else {
                listener.onComplicationDataTimeline(answer.createTimeline(ComplicationEntry.readAll(data), Instant.now()));
            }
        } catch (IOException | JSONException | RemoteException exception) {
            Log.w(LOG_TAG, "The complication " + id + " can't be shown.", exception);
        }
    }

    // For the watch's list of complications.
    @Nullable
    @Override
    public ComplicationData getPreviewData(@NonNull ComplicationType type) {
        int preview = getResources().getIdentifier("watchious_complication_" + id + "_preview", "string", getPackageName());
        try {
            return createAnswer(type).create(ComplicationEntry.readAll(getString(preview)).get(0));
        } catch (JSONException exception) {
            Log.w(LOG_TAG, "The complication " + id + " has no preview.", exception);
            return null;
        }
    }

    @NonNull
    private ComplicationAnswer createAnswer(@NonNull ComplicationType type) {
        return new ComplicationAnswer(this, id, getLabel(), type);
    }

    @NonNull
    private String getLabel() {
        PackageManager packages = getPackageManager();
        try {
            return packages.getServiceInfo(new ComponentName(this, getClass()), 0).loadLabel(packages).toString();
        } catch (PackageManager.NameNotFoundException exception) {
            throw new IllegalStateException(exception);
        }
    }

    // Null before the app has run for the first time.
    @Nullable
    private String readData() throws IOException {
        File file = new File(getNoBackupFilesDir(), "watchious/complications/" + id + ".json");
        try {
            return new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8);
        } catch (NoSuchFileException exception) {
            return null;
        }
    }
}
