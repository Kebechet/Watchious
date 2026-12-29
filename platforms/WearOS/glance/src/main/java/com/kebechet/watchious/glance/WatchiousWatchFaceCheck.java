package com.kebechet.watchious.glance;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.net.Uri;
import android.os.Build;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

// Not for data: Android creates an app's providers whenever it starts the app, with or without .NET. The receiver of WatchiousWatchFace.java
// loses its work when the app is stopped meanwhile, as dotnet run does right after installing it.
public final class WatchiousWatchFaceCheck extends ContentProvider {
    @Override
    public boolean onCreate() {
        Context app = getContext();
        if (app != null && Build.VERSION.SDK_INT >= Build.VERSION_CODES.BAKLAVA) {
            new Thread(() -> WatchiousWatchFace.update(app, () -> { }), "WatchiousWatchFace").start();
        }

        return true;
    }

    @Nullable
    @Override
    public Cursor query(@NonNull Uri uri, @Nullable String[] projection, @Nullable String selection, @Nullable String[] arguments, @Nullable String order) {
        return null;
    }

    @Nullable
    @Override
    public String getType(@NonNull Uri uri) {
        return null;
    }

    @Nullable
    @Override
    public Uri insert(@NonNull Uri uri, @Nullable ContentValues values) {
        return null;
    }

    @Override
    public int delete(@NonNull Uri uri, @Nullable String selection, @Nullable String[] arguments) {
        return 0;
    }

    @Override
    public int update(@NonNull Uri uri, @Nullable ContentValues values, @Nullable String selection, @Nullable String[] arguments) {
        return 0;
    }
}
