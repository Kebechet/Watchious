package com.kebechet.watchious.health;

import android.content.Context;
import android.os.SystemClock;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.health.services.client.HealthServices;
import androidx.health.services.client.PassiveListenerCallback;
import androidx.health.services.client.PassiveMonitoringClient;
import androidx.health.services.client.data.DataPointContainer;
import androidx.health.services.client.data.DataType;
import androidx.health.services.client.data.IntervalDataPoint;
import androidx.health.services.client.data.PassiveListenerConfig;
import androidx.health.services.client.data.PassiveMonitoringCapabilities;

import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;

import java.time.Instant;
import java.time.ZoneId;
import java.util.Arrays;
import java.util.List;
import java.util.Set;
import java.util.concurrent.Executor;
import java.util.stream.Collectors;
import java.util.stream.IntStream;

// What the user did since midnight, for WearOSDailyTotals.cs: the daily data types of Health Services' PassiveMonitoringClient. Its
// callback is another registration than the service of WatchiousHeartRate, so both work beside each other.
public final class WatchiousDailyTotals {
    public interface Listener {
        // total is the number of a Watchious.Health.DailyTotal.
        void onTotal(long daysSince1970, int total, double value);
    }

    public interface SupportCallback {
        // error is null on success.
        void onResult(@NonNull int[] totals, @Nullable String error);
    }

    // By the number of a Watchious.Health.DailyTotal.
    private static final List<DataType<?, ?>> TYPES = Arrays.asList(
        DataType.STEPS_DAILY, DataType.DISTANCE_DAILY, DataType.FLOORS_DAILY, DataType.CALORIES_DAILY);

    private final PassiveMonitoringClient client;
    private final Executor executor;

    public WatchiousDailyTotals(@NonNull Context context) {
        Context application = context.getApplicationContext();
        client = HealthServices.getClient(application).getPassiveMonitoringClient();
        executor = application.getMainExecutor();
    }

    public void getSupported(@NonNull SupportCallback callback) {
        ListenableFuture<PassiveMonitoringCapabilities> future = client.getCapabilitiesAsync();
        WatchiousHealthServices.complete(future, executor, error -> {
            if (error != null) {
                callback.onResult(new int[0], error);
                return;
            }
            Set<DataType<?, ?>> supported = Futures.getUnchecked(future).getSupportedDataTypesPassiveMonitoring();
            callback.onResult(IntStream.range(0, TYPES.size()).filter(total -> supported.contains(TYPES.get(total))).toArray(), null);
        });
    }

    // C# calls start and stop one after the other. callback comes when Health Services has registered the app.
    public void start(@NonNull int[] totals, @NonNull Listener listener, @NonNull WatchiousHealthServices.Callback callback) {
        PassiveListenerConfig config = PassiveListenerConfig.builder()
            .setDataTypes(Arrays.stream(totals).mapToObj(TYPES::get).collect(Collectors.toSet()))
            .build();
        client.setPassiveListenerCallback(config, executor, new PassiveListenerCallback() {
            @Override
            public void onRegistered() {
                // For what the sensors have counted, but not reported yet.
                client.flushAsync();
                callback.onComplete(null);
            }

            @Override
            public void onRegistrationFailed(@NonNull Throwable throwable) {
                callback.onComplete(throwable.getMessage() == null ? throwable.toString() : throwable.getMessage());
            }

            @Override
            public void onNewDataPointsReceived(@NonNull DataPointContainer data) {
                deliver(data, listener);
            }
        });
    }

    public void stop(@NonNull WatchiousHealthServices.Callback callback) {
        WatchiousHealthServices.complete(client.clearPassiveListenerCallbackAsync(), executor, callback);
    }

    private static void deliver(@NonNull DataPointContainer data, @NonNull Listener listener) {
        // Data points carry their time since boot.
        Instant bootInstant = Instant.ofEpochMilli(System.currentTimeMillis() - SystemClock.elapsedRealtime());
        for (IntervalDataPoint<?> point : data.getIntervalDataPoints()) {
            int total = TYPES.indexOf(point.getDataType());
            if (total >= 0) {
                long day = point.getEndInstant(bootInstant).atZone(ZoneId.systemDefault()).toLocalDate().toEpochDay();
                listener.onTotal(day, total, ((Number) point.getValue()).doubleValue());
            }
        }
    }
}
