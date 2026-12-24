package com.kebechet.watchious.health;

import android.content.ComponentName;
import android.content.Context;
import android.content.pm.PackageManager;
import android.os.SystemClock;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.health.services.client.HealthServices;
import androidx.health.services.client.HealthServicesClient;
import androidx.health.services.client.MeasureCallback;
import androidx.health.services.client.MeasureClient;
import androidx.health.services.client.data.Availability;
import androidx.health.services.client.data.DataPointContainer;
import androidx.health.services.client.data.DataType;
import androidx.health.services.client.data.DeltaDataType;
import androidx.health.services.client.data.MeasureCapabilities;
import androidx.health.services.client.data.PassiveListenerConfig;
import androidx.health.services.client.data.SampleDataPoint;

import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;

import java.time.Instant;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.Executor;
import java.util.stream.Collectors;

// The heart rate without a workout, for WearOSHeartRate.cs: live from Health Services' MeasureClient, and in the background from
// its PassiveMonitoringClient, through WatchiousHeartRateService.
public final class WatchiousHeartRate {
    public interface Listener {
        // The oldest first.
        void onHeartRates(@NonNull double[] beatsPerMinute, @NonNull long[] epochMilliseconds);
    }

    public interface BackgroundListener {
        // As above. The watch may end the app after onHandled.
        void onHeartRates(@NonNull double[] beatsPerMinute, @NonNull long[] epochMilliseconds, @NonNull Runnable onHandled);
    }

    public interface SupportCallback {
        // error is null on success.
        void onResult(boolean isSupported, @Nullable String error);
    }

    // The app's, which its process sets as it starts. WatchiousHeartRateService may be faster.
    @Nullable
    private static volatile BackgroundListener backgroundListener;
    private static final CountDownLatch BACKGROUND_LISTENER_SET = new CountDownLatch(1);

    private final Context context;
    private final HealthServicesClient client;
    private final Executor executor;
    @Nullable
    private MeasureCallback measureCallback;

    public WatchiousHeartRate(@NonNull Context context) {
        this.context = context.getApplicationContext();
        client = HealthServices.getClient(this.context);
        executor = this.context.getMainExecutor();
    }

    public void isSupported(@NonNull SupportCallback callback) {
        ListenableFuture<MeasureCapabilities> future = client.getMeasureClient().getCapabilitiesAsync();
        WatchiousHealthServices.complete(future, executor, error -> callback.onResult(
            error == null && Futures.getUnchecked(future).getSupportedDataTypesMeasure().contains(DataType.HEART_RATE_BPM), error));
    }

    // C# calls start and stop one after the other. callback comes when Health Services has registered the app.
    public void start(@NonNull Listener listener, @NonNull WatchiousHealthServices.Callback callback) {
        measureCallback = new MeasureCallback() {
            @Override
            public void onRegistered() {
                callback.onComplete(null);
            }

            @Override
            public void onRegistrationFailed(@NonNull Throwable throwable) {
                callback.onComplete(throwable.getMessage() == null ? throwable.toString() : throwable.getMessage());
            }

            @Override
            public void onAvailabilityChanged(@NonNull DeltaDataType<?, ?> dataType, @NonNull Availability availability) {
            }

            @Override
            public void onDataReceived(@NonNull DataPointContainer data) {
                deliver(data, listener);
            }
        };
        client.getMeasureClient().registerMeasureCallback(DataType.HEART_RATE_BPM, executor, measureCallback);
    }

    public void stop(@NonNull WatchiousHealthServices.Callback callback) {
        MeasureCallback current = measureCallback;
        measureCallback = null;
        if (current == null) {
            callback.onComplete(null);
            return;
        }
        MeasureClient measureClient = client.getMeasureClient();
        WatchiousHealthServices.complete(measureClient.unregisterMeasureCallbackAsync(DataType.HEART_RATE_BPM, current), executor, callback);
    }

    // Whether the app's manifest has WatchiousHeartRateService, which it has with WatchiousHealthInBackground.
    public boolean isBackgroundDeclared() {
        try {
            context.getPackageManager().getServiceInfo(new ComponentName(context, WatchiousHeartRateService.class), 0);
            return true;
        } catch (PackageManager.NameNotFoundException exception) {
            return false;
        }
    }

    // Health Services doesn't keep this over a restart of the watch, so the app calls it at each of its starts:
    // https://developer.android.com/health-and-fitness/health-services/monitor-background
    public void startInBackground(@NonNull BackgroundListener listener, @NonNull WatchiousHealthServices.Callback callback) {
        backgroundListener = listener;
        BACKGROUND_LISTENER_SET.countDown();
        PassiveListenerConfig config = PassiveListenerConfig.builder()
            .setDataTypes(Collections.singleton(DataType.HEART_RATE_BPM))
            .build();
        WatchiousHealthServices.complete(
            client.getPassiveMonitoringClient().setPassiveListenerServiceAsync(WatchiousHeartRateService.class, config),
            executor,
            callback);
    }

    public void stopInBackground(@NonNull WatchiousHealthServices.Callback callback) {
        WatchiousHealthServices.complete(client.getPassiveMonitoringClient().clearPassiveListenerServiceAsync(), executor, callback);
    }

    // Null when the app doesn't set one in time.
    @Nullable
    static BackgroundListener waitForBackgroundListener(long milliseconds) throws InterruptedException {
        BACKGROUND_LISTENER_SET.await(milliseconds, TimeUnit.MILLISECONDS);
        return backgroundListener;
    }

    static void deliver(@NonNull DataPointContainer data, @NonNull Listener listener) {
        // Data points carry their time since boot. A watch that isn't on a wrist gives 0.
        Instant bootInstant = Instant.ofEpochMilli(System.currentTimeMillis() - SystemClock.elapsedRealtime());
        List<SampleDataPoint<Double>> points = data.getData(DataType.HEART_RATE_BPM).stream()
            .filter(point -> point.getValue() > 0)
            .collect(Collectors.toList());
        if (!points.isEmpty()) {
            listener.onHeartRates(
                points.stream().mapToDouble(SampleDataPoint::getValue).toArray(),
                points.stream().mapToLong(point -> point.getTimeInstant(bootInstant).toEpochMilli()).toArray());
        }
    }
}
