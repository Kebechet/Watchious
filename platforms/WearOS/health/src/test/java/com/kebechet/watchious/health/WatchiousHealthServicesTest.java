package com.kebechet.watchious.health;

import static org.junit.Assert.assertEquals;
import static org.robolectric.Shadows.shadowOf;

import android.app.Application;
import android.os.Looper;

import androidx.annotation.NonNull;
import androidx.health.services.client.ExerciseClient;
import androidx.health.services.client.ExerciseUpdateCallback;
import androidx.health.services.client.data.DataPointContainer;
import androidx.health.services.client.data.ExerciseEndReason;
import androidx.health.services.client.data.ExerciseState;
import androidx.health.services.client.data.ExerciseStateInfo;
import androidx.health.services.client.data.ExerciseType;
import androidx.health.services.client.data.ExerciseUpdate;
import androidx.test.core.app.ApplicationProvider;

import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;
import com.google.common.util.concurrent.SettableFuture;

import java.lang.reflect.Proxy;
import java.time.Duration;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.annotation.Config;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 36)
public final class WatchiousHealthServicesTest {
    private final Application app = ApplicationProvider.getApplicationContext();
    private final SettableFuture<Void> answer = SettableFuture.create();
    private final List<String> events = new ArrayList<>();
    private ExerciseUpdateCallback updates;

    @Test
    public void start_isOver_onlyOnceTheExerciseExists() {
        start();

        answer.set(null);
        idle();
        assertEquals(Collections.emptyList(), events);

        updates.onExerciseUpdateReceived(update(ExerciseState.USER_STARTING));
        assertEquals(Collections.singletonList("started"), events);
    }

    @Test
    public void start_isOverAtOnce_whenTheFirstUpdateCameBeforeTheAnswer() {
        start();

        updates.onExerciseUpdateReceived(update(ExerciseState.USER_STARTING));
        idle();
        assertEquals(Collections.emptyList(), events);

        answer.set(null);
        idle();
        assertEquals(Collections.singletonList("started"), events);
    }

    @Test
    public void start_isOver_whenNoUpdateComes() {
        start();
        answer.set(null);
        idle();

        shadowOf(Looper.getMainLooper()).idleFor(Duration.ofMillis(WatchiousHealthServices.FIRST_UPDATE_TIMEOUT_MILLISECONDS));

        assertEquals(Collections.singletonList("started"), events);
    }

    @Test
    public void startThatFails_saysSo_withoutWaiting() {
        start();

        answer.setException(new IllegalStateException("Busy"));
        idle();

        assertEquals(Collections.singletonList("failed Busy"), events);
    }

    @Test
    public void exerciseThatEndsAtOnce_wasStarted() {
        start();
        answer.set(null);
        idle();

        updates.onExerciseUpdateReceived(update(ExerciseState.ENDED));

        assertEquals(Arrays.asList("ended", "started"), events);
    }

    private void start() {
        ExerciseClient client = (ExerciseClient) Proxy.newProxyInstance(
            getClass().getClassLoader(), new Class<?>[] { ExerciseClient.class }, (proxy, method, arguments) -> {
                switch (method.getName()) {
                    case "setUpdateCallback":
                        updates = (ExerciseUpdateCallback) arguments[1];
                        return null;
                    case "startExerciseAsync":
                        return answer;
                    case "clearUpdateCallbackAsync":
                        ListenableFuture<Void> cleared = Futures.immediateFuture(null);
                        return cleared;
                    default:
                        throw new UnsupportedOperationException(method.getName());
                }
            });
        new WatchiousHealthServices(app, null, false, client).startExercise(
            ExerciseType.RUNNING.getId(), 0, 0, false, new int[0], new double[0], new boolean[0], true, new Listener(), new StartCallback());
        idle();
    }

    private static void idle() {
        shadowOf(Looper.getMainLooper()).idle();
    }

    private static ExerciseUpdate update(ExerciseState state) {
        return new ExerciseUpdate(
            new DataPointContainer(Collections.emptyList()), Collections.emptySet(), Collections.emptySet(),
            new ExerciseStateInfo(state, ExerciseEndReason.USER_END), null, null, Duration.ZERO, null, Duration.ZERO, Collections.emptySet());
    }

    private final class StartCallback implements WatchiousHealthServices.StartCallback {
        @Override
        public void onStarted() {
            events.add("started");
        }

        @Override
        public void onOtherAppsExerciseRunning() {
            events.add("other app");
        }

        @Override
        public void onFailed(@NonNull String error) {
            events.add("failed " + error);
        }
    }

    private final class Listener implements WatchiousHealthServices.Listener {
        @Override
        public void onHeartRate(double beatsPerMinute, long epochMilliseconds) {
        }

        @Override
        public void onMetrics(@NonNull int[] metrics, @NonNull double[] values) {
        }

        @Override
        public void onLocations(@NonNull double[] numbers) {
        }

        @Override
        public void onStateChanged(boolean isPaused, long epochMilliseconds) {
            events.add(isPaused ? "paused" : "running");
        }

        @Override
        public void onEnded(int reason, long epochMilliseconds) {
            events.add("ended");
        }
    }
}
