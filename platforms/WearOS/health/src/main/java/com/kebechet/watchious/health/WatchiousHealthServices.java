package com.kebechet.watchious.health;

import android.content.Context;
import android.content.pm.PackageManager;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.health.services.client.ExerciseClient;
import androidx.health.services.client.ExerciseUpdateCallback;
import androidx.health.services.client.HealthServices;
import androidx.health.services.client.data.AggregateDataType;
import androidx.health.services.client.data.Availability;
import androidx.health.services.client.data.ComparisonType;
import androidx.health.services.client.data.CumulativeDataPoint;
import androidx.health.services.client.data.DataPointContainer;
import androidx.health.services.client.data.DataType;
import androidx.health.services.client.data.DataTypeCondition;
import androidx.health.services.client.data.ExerciseCapabilities;
import androidx.health.services.client.data.ExerciseConfig;
import androidx.health.services.client.data.ExerciseEndReason;
import androidx.health.services.client.data.ExerciseGoal;
import androidx.health.services.client.data.ExerciseInfo;
import androidx.health.services.client.data.ExerciseLapSummary;
import androidx.health.services.client.data.ExerciseState;
import androidx.health.services.client.data.ExerciseTrackedStatus;
import androidx.health.services.client.data.ExerciseType;
import androidx.health.services.client.data.ExerciseTypeCapabilities;
import androidx.health.services.client.data.ExerciseUpdate;
import androidx.health.services.client.data.LocationAccuracy;
import androidx.health.services.client.data.LocationData;
import androidx.health.services.client.data.SampleDataPoint;
import androidx.health.services.client.data.StatisticalDataPoint;

import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;

import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.Executor;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.stream.DoubleStream;

// Wear OS Health Services workouts for Watchious.Health, which .NET binds. Like WatchiousDataLayer, only platform
// and Java types appear in its public API; the Health Services callback is a private field.
public final class WatchiousHealthServices {
    public interface Listener {
        void onHeartRate(double beatsPerMinute, long epochMilliseconds);

        // The end of an update, after its heart rates: the other values it has, by the numbers of Watchious.Health.WorkoutMetric.
        void onMetrics(@NonNull int[] metrics, @NonNull double[] values);

        // Of an exercise with the metric ROUTE, the oldest first: 8 numbers for each, as RouteEncoding of Watchious.Health
        // reads them.
        void onLocations(@NonNull double[] numbers);

        void onStateChanged(boolean isPaused, long epochMilliseconds);

        // The exercise ended: through endExercise, or on its own when another app's exercise took over. reason is the number
        // of a Watchious.Health.WorkoutEndReason.
        void onEnded(int reason, long epochMilliseconds);
    }

    public interface StartCallback {
        void onStarted();

        void onOtherAppsExerciseRunning();

        void onFailed(@NonNull String error);
    }

    public interface CapabilitiesCallback {
        // The ids of the ExerciseTypes that the watch has, and for each what it measures (the bits 1 << WorkoutMetric) and whether the
        // watch can pause it by itself.
        void onCapabilities(@NonNull int[] exerciseTypes, @NonNull int[] metrics, @NonNull boolean[] canPauseAutomatically);

        void onFailed(@NonNull String error);
    }

    public interface LapCallback {
        // NaN for what the watch hasn't measured.
        void onLapEnded(
            long endEpochMilliseconds,
            double distance,
            double energyBurned,
            double averageHeartRate,
            double maxHeartRate,
            double minHeartRate);

        void onFailed(@NonNull String error);
    }

    public interface Callback {
        // error is null on success.
        void onComplete(@Nullable String error);
    }

    public interface RecoveryCallback {
        // isRunning: an exercise of this app still runs, and now reports to the listener.
        void onRecovered(boolean isRunning);
    }

    // Watchious.Health.WorkoutEndReason
    private static final int REASON_USER = 0;
    private static final int REASON_OTHER_APP = 1;
    private static final int REASON_PERMISSION_LOST = 2;
    private static final int REASON_SYSTEM = 3;

    private static final String HEALTH_SERVICES_PACKAGE = "com.google.android.wearable.healthservices";
    static final long FIRST_UPDATE_TIMEOUT_MILLISECONDS = 5000;

    // By the numbers of Watchious.Health.WorkoutMetric.
    private static final List<DataType<?, ?>> METRICS = Arrays.asList(
        DataType.HEART_RATE_BPM, DataType.CALORIES_TOTAL, DataType.DISTANCE_TOTAL, DataType.SPEED, DataType.LOCATION);
    private static final int ENERGY_BURNED = 1;
    private static final int DISTANCE = 2;
    private static final int SPEED = 3;
    private static final int ROUTE = 4;

    // By the numbers of Watchious.Health.WorkoutGoalKind.
    private static final int GOAL_DISTANCE = 0;
    private static final int GOAL_ENERGY_BURNED = 1;

    private final Context context;
    private final ExerciseClient exerciseClient;
    private final Executor executor;
    @Nullable
    private final String workoutRoute;
    private final Class<? extends WatchiousWorkoutService> workoutService;
    @Nullable
    private volatile String workoutChannelName;
    @Nullable
    private volatile String workoutText;
    private final ExerciseUpdateCallback updateCallback;
    // Of the exercise that was started last.
    private volatile CompletableFuture<Void> firstUpdate = new CompletableFuture<>();
    // Bumped by every start, recovery and detach: a recovery that finishes after a later detach or start mustn't attach
    // its listener, which may be gone by then.
    private final AtomicInteger attachments = new AtomicInteger();
    @Nullable
    private volatile Listener listener;
    // Until Health Services tells what it measured during the lap.
    @Nullable
    private volatile LapCallback lapCallback;
    private volatile Instant lapMarkedTime = Instant.EPOCH;
    // As getCapabilities got them last.
    private volatile Map<ExerciseType, ExerciseTypeCapabilities> capabilities = Collections.emptyMap();

    // workoutRoute is the page that a tap on a running workout opens.
    public WatchiousHealthServices(@NonNull Context context, @Nullable String workoutRoute, boolean hasOwnApplicationClass) {
        this(context, workoutRoute, hasOwnApplicationClass, HealthServices.getClient(context.getApplicationContext()).getExerciseClient());
    }

    WatchiousHealthServices(
        @NonNull Context context, @Nullable String workoutRoute, boolean hasOwnApplicationClass, @NonNull ExerciseClient exerciseClient) {
        Context applicationContext = context.getApplicationContext();
        this.context = applicationContext;
        this.exerciseClient = exerciseClient;
        executor = applicationContext.getMainExecutor();
        this.workoutRoute = workoutRoute;
        workoutService = hasOwnApplicationClass ? WatchiousInAppWorkoutService.class : WatchiousWorkoutService.class;
        updateCallback = new ExerciseUpdateCallback() {
            @Override
            public void onExerciseUpdateReceived(@NonNull ExerciseUpdate update) {
                deliver(update);
            }

            @Override
            public void onLapSummaryReceived(@NonNull ExerciseLapSummary lapSummary) {
                deliver(lapSummary);
            }

            @Override
            public void onRegistered() {
            }

            @Override
            public void onRegistrationFailed(@NonNull Throwable throwable) {
            }

            @Override
            public void onAvailabilityChanged(@NonNull DataType<?, ?> dataType, @NonNull Availability availability) {
            }
        };
    }

    // Whether the watch has Health Services, which is an app of its own.
    public static boolean isAvailable(@NonNull Context context) {
        try {
            return context.getPackageManager().getApplicationInfo(HEALTH_SERVICES_PACKAGE, 0).enabled;
        } catch (PackageManager.NameNotFoundException exception) {
            return false;
        }
    }

    public void getCapabilities(@NonNull CapabilitiesCallback callback) {
        ListenableFuture<ExerciseCapabilities> future = exerciseClient.getCapabilitiesAsync();
        complete(future, executor, error -> {
            if (error != null) {
                callback.onFailed(error);
                return;
            }
            capabilities = Futures.getUnchecked(future).getTypeToCapabilities();
            int[] exerciseTypes = new int[capabilities.size()];
            int[] metrics = new int[capabilities.size()];
            boolean[] canPauseAutomatically = new boolean[capabilities.size()];
            int index = 0;
            for (Map.Entry<ExerciseType, ExerciseTypeCapabilities> entry : capabilities.entrySet()) {
                exerciseTypes[index] = entry.getKey().getId();
                for (int metric = 0; metric < METRICS.size(); metric++) {
                    if (entry.getValue().getSupportedDataTypes().contains(METRICS.get(metric))) {
                        metrics[index] |= 1 << metric;
                    }
                }
                canPauseAutomatically[index] = entry.getValue().getSupportsAutoPauseAndResume();
                index++;
            }
            callback.onCapabilities(exerciseTypes, metrics, canPauseAutomatically);
        });
    }

    // exerciseType is an ExerciseType's id and metrics the bits 1 << WorkoutMetric, both as getCapabilities gives them:
    // Health Services refuses what the watch doesn't have. poolLengthMeters is 0 for anything but a swim in a pool. Health
    // Services runs one exercise at a time and ends another app's without a question, so Google's guide asks first:
    // https://developer.android.com/health-and-fitness/health-services/active-data
    // With the metric ROUTE the watch's GPS is on, which then measures the distance and the speed too.
    // The goals are by their numbers of WorkoutGoalKind, their values, and whether each is repeated. C# finds out by itself that one is
    // reached: they are here so that the watch wakes the app for it, as with the screen off it otherwise hands over what it measures
    // only now and then.
    public void startExercise(
        int exerciseType,
        int metrics,
        float poolLengthMeters,
        boolean pauseAutomatically,
        @NonNull int[] goalKinds,
        @NonNull double[] goalValues,
        @NonNull boolean[] areGoalsRepeated,
        boolean replaceOtherAppsExercise,
        @NonNull Listener listener,
        @NonNull StartCallback callback) {
        Set<DataType<?, ?>> dataTypes = new HashSet<>();
        for (int metric = 0; metric < METRICS.size(); metric++) {
            if ((metrics & (1 << metric)) != 0) {
                dataTypes.add(METRICS.get(metric));
            }
        }
        boolean usesLocation = dataTypes.contains(METRICS.get(ROUTE));
        ExerciseType type = ExerciseType.fromId(exerciseType);
        ExerciseTypeCapabilities typeCapabilities = capabilities.get(type);
        List<ExerciseGoal<?>> goals = new ArrayList<>();
        if (typeCapabilities != null) {
            // For the laps.
            if (dataTypes.contains(DataType.HEART_RATE_BPM) && typeCapabilities.getSupportedDataTypes().contains(DataType.HEART_RATE_BPM_STATS)) {
                dataTypes.add(DataType.HEART_RATE_BPM_STATS);
            }
            for (int index = 0; index < goalKinds.length; index++) {
                ExerciseGoal<?> goal = toGoal(typeCapabilities, goalKinds[index], goalValues[index], areGoalsRepeated[index]);
                if (goal == null) {
                    continue;
                }
                // Health Services wants a goal's metric among the measured ones, and the user may have refused it. The time is a goal
                // without being one of them: an exercise that is to measure it doesn't start.
                AggregateDataType<?, ?> dataType = goal.getDataTypeCondition().getDataType();
                if (dataType.equals(DataType.ACTIVE_EXERCISE_DURATION_TOTAL) || dataTypes.contains(dataType)) {
                    goals.add(goal);
                }
            }
        }
        ExerciseConfig config = ExerciseConfig.builder(type)
            .setDataTypes(dataTypes)
            .setIsAutoPauseAndResumeEnabled(pauseAutomatically)
            .setIsGpsEnabled(usesLocation)
            .setSwimmingPoolLengthMeters(poolLengthMeters)
            .setExerciseGoals(goals)
            .build();
        if (replaceOtherAppsExercise) {
            startNow(config, usesLocation, listener, callback);
            return;
        }
        ListenableFuture<ExerciseInfo> future = exerciseClient.getCurrentExerciseInfoAsync();
        complete(future, executor, error -> {
            if (error != null) {
                callback.onFailed(error);
            } else if (Futures.getUnchecked(future).getExerciseTrackedStatus() == ExerciseTrackedStatus.OTHER_APP_IN_PROGRESS) {
                callback.onOtherAppsExerciseRunning();
            } else {
                startNow(config, usesLocation, listener, callback);
            }
        });
    }

    // Null for a goal that the watch doesn't take, since Health Services refuses the whole exercise with one.
    @Nullable
    private static ExerciseGoal<?> toGoal(
        @NonNull ExerciseTypeCapabilities typeCapabilities, int kind, double value, boolean isRepeated) {
        switch (kind) {
            case GOAL_DISTANCE:
                return toGoal(typeCapabilities, DataType.DISTANCE_TOTAL, value, isRepeated);
            case GOAL_ENERGY_BURNED:
                return toGoal(typeCapabilities, DataType.CALORIES_TOTAL, value, isRepeated);
            default:
                return toGoal(typeCapabilities, DataType.ACTIVE_EXERCISE_DURATION_TOTAL, (long) Math.ceil(value), isRepeated);
        }
    }

    @Nullable
    private static <T extends Number> ExerciseGoal<T> toGoal(
        @NonNull ExerciseTypeCapabilities typeCapabilities,
        @NonNull AggregateDataType<T, ?> dataType,
        @NonNull T value,
        boolean isRepeated) {
        Map<AggregateDataType<?, ?>, Set<ComparisonType>> supported =
            isRepeated ? typeCapabilities.getSupportedMilestones() : typeCapabilities.getSupportedGoals();
        Set<ComparisonType> comparisons = supported.get(dataType);
        if (comparisons == null || !comparisons.contains(ComparisonType.GREATER_THAN_OR_EQUAL)) {
            return null;
        }
        DataTypeCondition<T, AggregateDataType<T, ?>> condition =
            new DataTypeCondition<>(dataType, value, ComparisonType.GREATER_THAN_OR_EQUAL);
        return isRepeated ? ExerciseGoal.createMilestone(condition, value) : ExerciseGoal.createOneTimeGoal(condition);
    }

    private void startNow(
        @NonNull ExerciseConfig config,
        boolean usesLocation,
        @NonNull Listener listener,
        @NonNull StartCallback callback) {
        attachments.incrementAndGet();
        CompletableFuture<Void> firstUpdate = new CompletableFuture<>();
        this.firstUpdate = firstUpdate;
        this.listener = listener;
        exerciseClient.setUpdateCallback(executor, updateCallback);
        complete(exerciseClient.startExerciseAsync(config), executor, error -> {
            // C# forgets a workout that failed to start, so nothing else would remove them.
            if (error != null) {
                this.listener = null;
                exerciseClient.clearUpdateCallbackAsync(updateCallback);
                callback.onFailed(error);
            } else {
                startWorkoutService(usesLocation);
                // Health Services can answer a moment before the exercise exists. Until the first update it says that none is running,
                // and may refuse to end it: https://github.com/Kebechet/Watchious/issues/434
                firstUpdate.thenRun(callback::onStarted);
                new Handler(Looper.getMainLooper()).postDelayed(() -> firstUpdate.complete(null), FIRST_UPDATE_TIMEOUT_MILLISECONDS);
            }
        });
    }

    // The name of a workout's channel and the text of its notification, in the app's language. Before startExercise and
    // recoverExercise, as the language can change.
    public void setWorkoutTexts(@NonNull String channelName, @NonNull String text) {
        workoutChannelName = channelName;
        workoutText = text;
    }

    private void startWorkoutService(boolean usesLocation) {
        WatchiousWorkoutService.start(context, workoutService, workoutRoute, usesLocation, workoutChannelName, workoutText);
    }

    // After the app was closed or restarted: the exercise this app started, if Health Services still runs it, reports
    // to listener again. usesLocation: it was started with the metric ROUTE.
    public void recoverExercise(boolean usesLocation, @NonNull Listener listener, @NonNull RecoveryCallback callback) {
        int attachment = attachments.incrementAndGet();
        ListenableFuture<ExerciseInfo> future = exerciseClient.getCurrentExerciseInfoAsync();
        future.addListener(() -> {
            boolean isRunning = false;
            try {
                isRunning = future.get().getExerciseTrackedStatus() == ExerciseTrackedStatus.OWNED_EXERCISE_IN_PROGRESS;
            } catch (ExecutionException exception) {
                isRunning = false;
            } catch (InterruptedException exception) {
                Thread.currentThread().interrupt();
            }
            if (isRunning && attachments.get() == attachment) {
                this.listener = listener;
                exerciseClient.setUpdateCallback(executor, updateCallback);
                startWorkoutService(usesLocation);
            } else if (!isRunning) {
                // It ended while the app was away: nothing is left for the foreground service to keep alive.
                exerciseClient.clearUpdateCallbackAsync(updateCallback);
                WatchiousWorkoutService.stop(context, workoutService);
            }
            callback.onRecovered(isRunning);
        }, executor);
    }

    // The app goes away while the exercise runs on: no more updates to the listener until recoverExercise. The update
    // callback stays registered, since Health Services ends an exercise whose app has none (AUTO_END_MISSING_LISTENER)
    // and the exercise's end, also while the app is away, has to stop the foreground service.
    public void detach() {
        attachments.incrementAndGet();
        listener = null;
    }

    // One at a time.
    public void markLap(@NonNull LapCallback callback) {
        lapMarkedTime = Instant.now();
        lapCallback = callback;
        complete(exerciseClient.markLapAsync(), executor, error -> {
            if (error != null) {
                lapCallback = null;
                callback.onFailed(error);
            }
        });
    }

    private void deliver(@NonNull ExerciseLapSummary lap) {
        LapCallback callback = lapCallback;
        // The summary of an earlier lap can come so late that C# no longer waits for it.
        if (callback == null || lap.getEndTime().isBefore(lapMarkedTime.minusSeconds(1))) {
            return;
        }
        lapCallback = null;
        DataPointContainer measured = lap.getLapMetrics();
        CumulativeDataPoint<Double> distance = measured.getData(DataType.DISTANCE_TOTAL);
        CumulativeDataPoint<Double> calories = measured.getData(DataType.CALORIES_TOTAL);
        StatisticalDataPoint<Double> heartRate = measured.getData(DataType.HEART_RATE_BPM_STATS);
        callback.onLapEnded(
            lap.getEndTime().toEpochMilli(),
            distance == null ? Double.NaN : distance.getTotal(),
            calories == null ? Double.NaN : calories.getTotal(),
            heartRate == null ? Double.NaN : heartRate.getAverage(),
            heartRate == null ? Double.NaN : heartRate.getMax(),
            heartRate == null ? Double.NaN : heartRate.getMin());
    }

    public void pauseExercise(@NonNull Callback callback) {
        complete(exerciseClient.pauseExerciseAsync(), executor, callback);
    }

    public void resumeExercise(@NonNull Callback callback) {
        complete(exerciseClient.resumeExerciseAsync(), executor, callback);
    }

    public void endExercise(@NonNull Callback callback) {
        complete(exerciseClient.endExerciseAsync(), executor, error -> {
            // Otherwise the exercise may run on, and C# asks with recoverExercise.
            if (error == null) {
                listener = null;
                exerciseClient.clearUpdateCallbackAsync(updateCallback);
                WatchiousWorkoutService.stop(context, workoutService);
            }
            callback.onComplete(error);
        });
    }

    private void deliver(@NonNull ExerciseUpdate update) {
        Listener current = listener;
        if (current != null) {
            // Data points carry their time since boot.
            Instant bootInstant = Instant.ofEpochMilli(System.currentTimeMillis() - SystemClock.elapsedRealtime());
            for (SampleDataPoint<Double> point : update.getLatestMetrics().getData(DataType.HEART_RATE_BPM)) {
                current.onHeartRate(point.getValue(), point.getTimeInstant(bootInstant).toEpochMilli());
            }
            deliverMetrics(current, update.getLatestMetrics());
            deliverLocations(current, update.getLatestMetrics().getData(DataType.LOCATION), bootInstant);
        }
        ExerciseState state = update.getExerciseStateInfo().getState();
        long time = toEpochMilliseconds(update);
        if (state.isEnded()) {
            listener = null;
            exerciseClient.clearUpdateCallbackAsync(updateCallback);
            WatchiousWorkoutService.stop(context, workoutService);
            if (current != null) {
                current.onEnded(toReason(update.getExerciseStateInfo().getEndReason()), time);
            }
        } else if (current != null && (state.isPaused() || state.equals(ExerciseState.ACTIVE))) {
            current.onStateChanged(state.isPaused(), time);
        }
        firstUpdate.complete(null);
    }

    // When it happened: an update can arrive later than that.
    private static long toEpochMilliseconds(@NonNull ExerciseUpdate update) {
        long now = System.currentTimeMillis();
        try {
            return Math.min(now, now - SystemClock.elapsedRealtime() + update.getUpdateDurationFromBoot().toMillis());
        } catch (IllegalStateException exception) {
            // The watch's Health Services is too old to tell.
            return now;
        }
    }

    private static int toReason(int endReason) {
        switch (endReason) {
            case ExerciseEndReason.USER_END:
                return REASON_USER;
            case ExerciseEndReason.AUTO_END_SUPERSEDED:
                return REASON_OTHER_APP;
            case ExerciseEndReason.AUTO_END_PERMISSION_LOST:
                return REASON_PERMISSION_LOST;
            default:
                return REASON_SYSTEM;
        }
    }

    private static void deliverMetrics(@NonNull Listener listener, @NonNull DataPointContainer latest) {
        Map<Integer, Double> values = new HashMap<>();
        CumulativeDataPoint<Double> calories = latest.getData(DataType.CALORIES_TOTAL);
        if (calories != null) {
            values.put(ENERGY_BURNED, calories.getTotal());
        }
        CumulativeDataPoint<Double> distance = latest.getData(DataType.DISTANCE_TOTAL);
        if (distance != null) {
            values.put(DISTANCE, distance.getTotal());
        }
        List<SampleDataPoint<Double>> speeds = latest.getData(DataType.SPEED);
        if (!speeds.isEmpty()) {
            values.put(SPEED, speeds.get(speeds.size() - 1).getValue());
        }
        int[] metrics = values.keySet().stream().mapToInt(Integer::intValue).toArray();
        listener.onMetrics(metrics, Arrays.stream(metrics).mapToDouble(values::get).toArray());
    }

    private static void deliverLocations(
        @NonNull Listener listener,
        @NonNull List<SampleDataPoint<LocationData>> points,
        @NonNull Instant bootInstant) {
        if (points.isEmpty()) {
            return;
        }
        double[] numbers = points.stream().flatMapToDouble(point -> {
            LocationData location = point.getValue();
            double horizontalAccuracy = Double.NaN;
            double verticalAccuracy = Double.NaN;
            if (point.getAccuracy() instanceof LocationAccuracy) {
                LocationAccuracy accuracy = (LocationAccuracy) point.getAccuracy();
                horizontalAccuracy = toKnown(accuracy.getHorizontalPositionErrorMeters());
                verticalAccuracy = toKnown(accuracy.getVerticalPositionErrorMeters());
            }
            return DoubleStream.of(
                location.getLatitude(),
                location.getLongitude(),
                location.getAltitude(),
                horizontalAccuracy,
                verticalAccuracy,
                Double.NaN,
                location.getBearing(),
                point.getTimeInstant(bootInstant).toEpochMilli() / 1000d);
        }).toArray();
        listener.onLocations(numbers);
    }

    // Health Services has NaN for an unknown altitude and course, but this for an accuracy.
    private static double toKnown(double accuracy) {
        return accuracy == Double.MAX_VALUE ? Double.NaN : accuracy;
    }

    static void complete(@NonNull ListenableFuture<?> future, @NonNull Executor executor, @NonNull Callback callback) {
        future.addListener(() -> {
            String error = null;
            try {
                future.get();
            } catch (ExecutionException exception) {
                Throwable cause = exception.getCause() == null ? exception : exception.getCause();
                error = cause.getMessage() == null ? cause.toString() : cause.getMessage();
            } catch (InterruptedException exception) {
                Thread.currentThread().interrupt();
                error = "Interrupted.";
            }
            callback.onComplete(error);
        }, executor);
    }
}
