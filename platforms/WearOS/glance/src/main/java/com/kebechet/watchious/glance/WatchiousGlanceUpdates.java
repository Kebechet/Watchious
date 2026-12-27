package com.kebechet.watchious.glance;

import android.content.BroadcastReceiver;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;

import androidx.annotation.NonNull;
import androidx.wear.tiles.TileService;
import androidx.wear.watchface.complications.datasource.ComplicationDataSourceUpdateRequester;

// C# has written something new for a complication or a card (WearOSGlanceSurface.cs). It can't ask AndroidX itself for a complication:
// from Wear OS 6 on, AndroidX gets the data from the service on its own and gives it to the system, which works only in the service's
// process.
public final class WatchiousGlanceUpdates extends BroadcastReceiver {
    private static final String CARDS = "cards";

    @Override
    public void onReceive(@NonNull Context context, @NonNull Intent intent) {
        String id = intent.getStringExtra("id");
        if (CARDS.equals(intent.getStringExtra("kind"))) {
            TileService.getUpdater(context).requestUpdate(findService("Card_" + id));
        } else {
            ComponentName service = new ComponentName(context, WatchiousGlanceUpdates.class.getPackageName() + ".Complication_" + id);
            ComplicationDataSourceUpdateRequester.create(context, service).requestUpdateAll();
        }
    }

    // One of the classes that the build has written (WearOSGlanceFiles.cs in Watchious.Doctor).
    @NonNull
    private static Class<? extends TileService> findService(@NonNull String name) {
        try {
            return Class.forName(WatchiousGlanceUpdates.class.getPackageName() + "." + name).asSubclass(TileService.class);
        } catch (ClassNotFoundException exception) {
            throw new IllegalStateException(exception);
        }
    }
}
