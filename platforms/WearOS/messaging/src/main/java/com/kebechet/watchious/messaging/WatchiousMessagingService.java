package com.kebechet.watchious.messaging;

import android.util.Log;

import androidx.annotation.NonNull;

import com.google.android.gms.wearable.DataEventBuffer;
import com.google.android.gms.wearable.DataItem;
import com.google.android.gms.wearable.MessageEvent;
import com.google.android.gms.wearable.WearableListenerService;

import java.util.List;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

// Play Services binds this when the phone sends something, and with it starts a closed app, whose process then starts
// WatchiousDataLayer. The process may end once these return, so they wait until the app is done. They run on a thread of
// the service.
public final class WatchiousMessagingService extends WearableListenerService {
    private static final long START_MILLIS = 10_000;
    private static final long HANDLED_MILLIS = 30_000;

    @Override
    public void onMessageReceived(@NonNull MessageEvent messageEvent) {
        CountDownLatch handled = new CountDownLatch(1);
        deliver(handled, dataLayer -> dataLayer.deliver(messageEvent, handled));
    }

    // The service base class releases the buffer.
    @Override
    public void onDataChanged(@NonNull DataEventBuffer dataEvents) {
        List<DataItem> items = WatchiousDataLayer.changedItems(dataEvents);
        CountDownLatch handled = new CountDownLatch(items.size());
        deliver(handled, dataLayer -> dataLayer.deliver(items, handled));
    }

    private static void deliver(@NonNull CountDownLatch handled, @NonNull Delivery delivery) {
        try {
            WatchiousDataLayer dataLayer = WatchiousDataLayer.waitForStart(START_MILLIS);
            if (dataLayer == null) {
                Log.e(WatchiousDataLayer.LOG_TAG, "Something from the phone got lost: the app doesn't listen (AddPhoneMessaging).");
                return;
            }
            delivery.deliverTo(dataLayer);
            if (!handled.await(HANDLED_MILLIS, TimeUnit.MILLISECONDS)) {
                Log.w(WatchiousDataLayer.LOG_TAG, "The app still handles what the phone sent.");
            }
        } catch (InterruptedException exception) {
            Thread.currentThread().interrupt();
        }
    }

    private interface Delivery {
        void deliverTo(@NonNull WatchiousDataLayer dataLayer);
    }
}
