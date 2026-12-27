package com.kebechet.watchious.glance;

import android.app.Service;
import android.content.ComponentName;
import android.content.pm.PackageManager;

import androidx.annotation.NonNull;

final class GlanceLabel {
    private GlanceLabel() {
    }

    // The name of a complication or a card, as the watch lists it.
    @NonNull
    static String of(@NonNull Service service) {
        PackageManager packages = service.getPackageManager();
        try {
            return packages.getServiceInfo(new ComponentName(service, service.getClass()), 0).loadLabel(packages).toString();
        } catch (PackageManager.NameNotFoundException exception) {
            throw new IllegalStateException(exception);
        }
    }
}
