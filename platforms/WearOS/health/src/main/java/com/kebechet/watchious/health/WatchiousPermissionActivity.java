package com.kebechet.watchious.health;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Bundle;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicInteger;

// Asks for runtime permissions on behalf of Watchious.Health, which has no activity of its own to get the answer
// in: a transparent activity shows the system's dialogs and tells when they are over.
public final class WatchiousPermissionActivity extends Activity {
    public interface Callback {
        // isScreenShown: Android asked the user. It asks for a permission at most twice, and after that denies it at once.
        void onResult(boolean isScreenShown);
    }

    private static final String PermissionsExtra = "permissions";
    private static final String RequestIdExtra = "requestId";
    private static final AtomicInteger lastRequestId = new AtomicInteger();
    // Each request keeps its own callback, so two requests at once both get their answer.
    private static final Map<Integer, Callback> pendingCallbacks = new ConcurrentHashMap<>();

    // Android's dialog covered this activity, or outlived an earlier instance of it.
    private boolean isScreenShown;

    public static void request(@NonNull Context context, @NonNull String[] permissions, @NonNull Callback callback) {
        List<String> missing = new ArrayList<>();
        for (String permission : permissions) {
            if (context.checkSelfPermission(permission) != PackageManager.PERMISSION_GRANTED) {
                missing.add(permission);
            }
        }
        if (missing.isEmpty()) {
            callback.onResult(false);
            return;
        }

        int requestId = lastRequestId.incrementAndGet();
        pendingCallbacks.put(requestId, callback);
        Intent intent = new Intent(context, WatchiousPermissionActivity.class)
            .putExtra(PermissionsExtra, missing.toArray(new String[0]))
            .putExtra(RequestIdExtra, requestId)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        context.startActivity(intent);
    }

    @Override
    protected void onCreate(@Nullable Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        // Recreated (after a configuration change), the activity gets the answer to the request it already made.
        if (savedInstanceState == null) {
            requestPermissions(requestedPermissions(), 1);
        } else {
            isScreenShown = true;
        }
    }

    @Override
    protected void onStop() {
        super.onStop();
        isScreenShown = true;
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, @NonNull String[] permissions, @NonNull int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        finish();
        reportResult();
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        // Closed without an answer.
        if (isFinishing()) {
            reportResult();
        }
    }

    // The caller looks up what is granted: an interrupted request reports onRequestPermissionsResult's arrays empty, which
    // would read as all granted.
    private void reportResult() {
        Callback callback = pendingCallbacks.remove(getIntent().getIntExtra(RequestIdExtra, 0));
        if (callback != null) {
            callback.onResult(isScreenShown);
        }
    }

    @NonNull
    private String[] requestedPermissions() {
        String[] permissions = getIntent().getStringArrayExtra(PermissionsExtra);
        return permissions == null ? new String[0] : permissions;
    }
}
