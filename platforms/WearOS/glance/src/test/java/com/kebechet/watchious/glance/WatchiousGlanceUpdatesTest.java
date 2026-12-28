package com.kebechet.watchious.glance;

import static org.junit.Assert.assertEquals;
import static org.robolectric.Shadows.shadowOf;

import android.app.Application;
import android.content.ComponentName;
import android.content.Context;
import android.content.ContextWrapper;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.ReceiverCallNotAllowedException;
import android.content.ServiceConnection;

import androidx.test.core.app.ApplicationProvider;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.annotation.Config;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 36)
public final class WatchiousGlanceUpdatesTest {
    private static final String UPDATES = "androidx.wear.tiles.action.BIND_UPDATE_REQUESTER";

    private final Application app = ApplicationProvider.getApplicationContext();

    @Test
    public void card_isAskedFor_thoughAReceiverMayNotBindAService() throws Exception {
        ComponentName system = new ComponentName("com.google.android.wearable.app", "TileUpdates");
        shadowOf(app.getPackageManager()).addServiceIfNotPresent(system);
        shadowOf(app.getPackageManager()).addIntentFilterForService(system, new IntentFilter(UPDATES));

        new WatchiousGlanceUpdates().onReceive(new ReceiverContext(app), new Intent().putExtra("kind", "cards").putExtra("id", "today"));

        assertEquals(system, shadowOf(app).getNextStartedService().getComponent());
    }

    // Android gives a receiver of the manifest a context like this one.
    private static final class ReceiverContext extends ContextWrapper {
        ReceiverContext(Context context) {
            super(context);
        }

        @Override
        public boolean bindService(Intent service, ServiceConnection connection, int flags) {
            throw new ReceiverCallNotAllowedException("BroadcastReceiver components are not allowed to bind to services");
        }
    }
}
