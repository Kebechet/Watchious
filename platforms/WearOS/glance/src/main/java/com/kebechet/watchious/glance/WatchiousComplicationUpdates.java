package com.kebechet.watchious.glance;

import android.content.BroadcastReceiver;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;

import androidx.annotation.NonNull;
import androidx.wear.watchface.complications.datasource.ComplicationDataSourceUpdateRequester;

// C# has written something new for a complication (WearOSComplicationSurface.cs). It can't ask AndroidX itself: from Wear OS 6 on,
// AndroidX gets the data from the service on its own and gives it to the system, which works only in the service's process.
public final class WatchiousComplicationUpdates extends BroadcastReceiver {
    private static final String EXTRA_SERVICE = "service";

    @Override
    public void onReceive(@NonNull Context context, @NonNull Intent intent) {
        ComponentName service = new ComponentName(context, intent.getStringExtra(EXTRA_SERVICE));
        ComplicationDataSourceUpdateRequester.create(context, service).requestUpdateAll();
    }
}
