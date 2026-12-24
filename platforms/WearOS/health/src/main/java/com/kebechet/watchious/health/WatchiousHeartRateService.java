package com.kebechet.watchious.health;

import android.os.PowerManager;
import android.util.Log;

import androidx.annotation.NonNull;
import androidx.health.services.client.PassiveListenerService;
import androidx.health.services.client.data.DataPointContainer;

import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

// Health Services binds this when it has heart rates for the app, and with it starts a closed app, whose process then starts
// WatchiousHeartRate. The process may end once this returns, and the watch may sleep, so it waits until the app is done. It runs on
// a thread of Health Services' connection.
public final class WatchiousHeartRateService extends PassiveListenerService {
    private static final long START_MILLIS = 10_000;
    private static final long HANDLED_MILLIS = 30_000;

    @Override
    public void onNewDataPointsReceived(@NonNull DataPointContainer dataPoints) {
        PowerManager.WakeLock wakeLock = getSystemService(PowerManager.class)
            .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "watchious:heartrate");
        wakeLock.acquire(START_MILLIS + HANDLED_MILLIS);
        try {
            WatchiousHeartRate.BackgroundListener listener = WatchiousHeartRate.waitForBackgroundListener(START_MILLIS);
            if (listener == null) {
                Log.e("Watchious", "Heart rates got lost: the app has no IHeartRateHandler (AddHeartRateHandler).");
                return;
            }
            WatchiousHeartRate.deliver(dataPoints, (beatsPerMinute, epochMilliseconds) -> {
                CountDownLatch handled = new CountDownLatch(1);
                listener.onHeartRates(beatsPerMinute, epochMilliseconds, handled::countDown);
                try {
                    handled.await(HANDLED_MILLIS, TimeUnit.MILLISECONDS);
                } catch (InterruptedException exception) {
                    Thread.currentThread().interrupt();
                }
            });
        } catch (InterruptedException exception) {
            Thread.currentThread().interrupt();
        } finally {
            wakeLock.release();
        }
    }

    // Health Services has unregistered the app. It registers again when the user allows the heart rate again, or at its next start.
    @Override
    public void onPermissionLost() {
        Log.w("Watchious", "The app gets no more heart rates in the background: the user took the permission away.");
    }
}
