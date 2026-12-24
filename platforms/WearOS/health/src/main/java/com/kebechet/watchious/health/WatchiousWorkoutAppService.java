package com.kebechet.watchious.health;

import android.app.Service;
import android.content.Intent;
import android.os.Binder;
import android.os.IBinder;

import androidx.annotation.Nullable;

// Runs in the app's process and does nothing there. WatchiousWorkoutService is bound to it, which makes Android start the process
// again when it dies during a workout.
public final class WatchiousWorkoutAppService extends Service {
    private final Binder binder = new Binder();

    @Nullable
    @Override
    public IBinder onBind(Intent intent) {
        return binder;
    }
}
