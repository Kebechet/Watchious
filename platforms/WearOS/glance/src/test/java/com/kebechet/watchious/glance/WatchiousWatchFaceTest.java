package com.kebechet.watchious.glance;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.robolectric.Shadows.shadowOf;

import android.app.Application;
import android.content.Context;
import android.content.pm.PackageInfo;
import android.os.Bundle;
import android.os.OutcomeReceiver;
import android.os.ParcelFileDescriptor;
import android.os.ResultReceiver;

import androidx.test.core.app.ApplicationProvider;

import com.google.wear.Sdk;
import com.google.wear.services.watchfaces.watchfacepush.ListWatchFaceSlotsResponse;
import com.google.wear.services.watchfaces.watchfacepush.WatchFacePushManager;
import com.google.wear.services.watchfaces.watchfacepush.WatchFaceSlot;

import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.annotation.Config;
import org.robolectric.annotation.Implementation;
import org.robolectric.annotation.Implements;
import org.robolectric.shadow.api.Shadow;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.Executor;

// The watch's own library throws in a test, so each of its classes that is used has a stand-in here.
@RunWith(RobolectricTestRunner.class)
@Config(sdk = 36, instrumentedPackages = "com.google.wear", shadows = {
    WatchiousWatchFaceTest.FakeSdk.class,
    WatchiousWatchFaceTest.FakeWatch.class,
    WatchiousWatchFaceTest.FakeSlots.class,
    WatchiousWatchFaceTest.FakeSlot.class,
    WatchiousWatchFaceTest.FakeRefusal.class
})
public final class WatchiousWatchFaceTest {
    private final Application app = ApplicationProvider.getApplicationContext();
    private int done;

    @Before
    public void install() {
        FakeWatch.calls.clear();
        FakeWatch.installed = app.getPackageName() + ".watchfacepush.watchious";
        FakeWatch.fingerprint = "f1";
        FakeWatch.isActive = false;
        FakeWatch.error = null;
        PackageInfo info = shadowOf(app.getPackageManager()).getInternalMutablePackageInfo(app.getPackageName());
        info.firstInstallTime = 1;
        info.lastUpdateTime = 1;
        info.applicationInfo.metaData = new Bundle();
        info.applicationInfo.metaData.putString("com.google.android.wearable.marketplace.DEFAULT_WATCHFACE_VALIDATION_TOKEN", "token");
        info.applicationInfo.metaData.putString("com.kebechet.watchious.watch_face", "f1");
    }

    @After
    public void leavesNoCopyOfTheFace() {
        assertFalse(new File(app.getCacheDir(), "watchious_default_watchface.apk").exists());
    }

    @Test
    public void sameFace_isNotUpdated_andTheWatchIsAskedOnceAfterEachInstallation() {
        update();
        update();
        updateApp(2);
        update();

        assertEquals(List.of("list", "list"), FakeWatch.calls);
        assertEquals(3, done);
    }

    @Test
    public void otherFace_isUpdated_withTheAppsToken() {
        FakeWatch.fingerprint = "f0";

        update();
        update();

        assertEquals(List.of("list", "update slot token a face"), FakeWatch.calls);
        assertEquals(2, done);
    }

    @Test
    public void faceThatTheUserRemoved_staysAway() {
        FakeWatch.installed = "com.other.watchfacepush.watchious";
        FakeWatch.fingerprint = "f0";

        update();
        update();
        updateApp(2);
        update();

        assertEquals(List.of("list", "list"), FakeWatch.calls);
        assertEquals(3, done);
    }

    // Wear OS installs a face only with the app's first installation.
    @Test
    public void firstFace_ofAnAppThatWasThereBefore_isAdded_once() {
        FakeWatch.installed = null;
        updateApp(2);

        update();
        updateApp(3);
        update();

        assertEquals(List.of("list", "add token a face", "list"), FakeWatch.calls);
        assertEquals(2, done);
    }

    @Test
    public void refusedUpdate_isTriedAgain() {
        FakeWatch.fingerprint = "f0";
        FakeWatch.error = new IllegalStateException("The watch is busy");

        update();
        FakeWatch.error = null;
        update();
        update();

        assertEquals(List.of("list", "update slot token a face", "list", "update slot token a face"), FakeWatch.calls);
        assertEquals(3, done);
    }

    @Test
    public void state_isWhatTheWatchSays() {
        List<Integer> answers = new ArrayList<>();

        WatchiousWatchFace.getState(app, receiver(answers));
        FakeWatch.isActive = true;
        WatchiousWatchFace.getState(app, receiver(answers));
        FakeWatch.isActive = false;
        FakeWatch.installed = null;
        WatchiousWatchFace.getState(app, receiver(answers));

        assertEquals(List.of(WatchiousWatchFace.INSTALLED, WatchiousWatchFace.ACTIVE, WatchiousWatchFace.NOT_INSTALLED), answers);
    }

    @Test
    public void install_addsOnlyAFaceThatIsMissing() {
        List<Integer> answers = new ArrayList<>();

        WatchiousWatchFace.install(app, receiver(answers));
        FakeWatch.installed = null;
        WatchiousWatchFace.install(app, receiver(answers));

        assertEquals(List.of("list", "list", "add token a face"), FakeWatch.calls);
        assertEquals(List.of(WatchiousWatchFace.INSTALLED, WatchiousWatchFace.INSTALLED), answers);
    }

    @Test
    public void secondActivation_isNoError() {
        List<Integer> answers = new ArrayList<>();

        WatchiousWatchFace.activate(app, receiver(answers));
        FakeWatch.error = new WatchFacePushManager.SetActiveException(2);
        WatchiousWatchFace.activate(app, receiver(answers));
        FakeWatch.error = new WatchFacePushManager.SetActiveException(1);
        WatchiousWatchFace.activate(app, receiver(answers));

        assertEquals(List.of("list", "activate slot", "list", "activate slot", "list", "activate slot"), FakeWatch.calls);
        assertEquals(List.of(WatchiousWatchFace.ACTIVE, WatchiousWatchFace.INSTALLED, WatchiousWatchFace.FAILED), answers);
    }

    private void updateApp(long time) {
        shadowOf(app.getPackageManager()).getInternalMutablePackageInfo(app.getPackageName()).lastUpdateTime = time;
    }

    private void update() {
        WatchiousWatchFace.update(app, () -> done++);
    }

    private static ResultReceiver receiver(List<Integer> answers) {
        return new ResultReceiver(null) {
            @Override
            protected void onReceiveResult(int state, Bundle data) {
                answers.add(state);
            }
        };
    }

    @Implements(Sdk.class)
    public static final class FakeSdk {
        @Implementation
        protected static <T> T getWearManager(Context context, Class<T> type) {
            return Shadow.newInstanceOf(type);
        }
    }

    @Implements(WatchFacePushManager.class)
    public static final class FakeWatch {
        static final List<String> calls = new ArrayList<>();
        static String installed;
        static String fingerprint;
        static boolean isActive;
        static Exception error;

        @Implementation
        protected void __constructor__() {
        }

        @Implementation
        protected void listWatchFaceSlots(Executor executor, OutcomeReceiver<ListWatchFaceSlotsResponse, WatchFacePushManager.ListException> receiver) {
            calls.add("list");
            receiver.onResult(Shadow.newInstanceOf(ListWatchFaceSlotsResponse.class));
        }

        @Implementation
        protected void isWatchFaceActive(String face, Executor executor, OutcomeReceiver<Boolean, WatchFacePushManager.IsActiveException> receiver) {
            receiver.onResult(face.equals(installed) && isActive);
        }

        @Implementation
        protected void addWatchFace(ParcelFileDescriptor file, String token, Executor executor, OutcomeReceiver<WatchFaceSlot, WatchFacePushManager.AddException> receiver) {
            calls.add("add " + token + " " + read(file));
            answer(receiver);
        }

        @Implementation
        protected void updateWatchFace(String slot, ParcelFileDescriptor file, String token, Executor executor, OutcomeReceiver<WatchFaceSlot, WatchFacePushManager.UpdateException> receiver) {
            calls.add("update " + slot + " " + token + " " + read(file));
            answer(receiver);
        }

        @Implementation
        protected void setWatchFaceAsActive(String slot, Executor executor, OutcomeReceiver<Void, WatchFacePushManager.SetActiveException> receiver) {
            calls.add("activate " + slot);
            answer(receiver);
        }

        @SuppressWarnings("unchecked")
        private static <T, E extends Exception> void answer(OutcomeReceiver<T, E> receiver) {
            if (error == null) {
                receiver.onResult(null);
            } else {
                receiver.onError((E) error);
            }
        }

        private static String read(ParcelFileDescriptor file) {
            try (ParcelFileDescriptor.AutoCloseInputStream stream = new ParcelFileDescriptor.AutoCloseInputStream(file.dup())) {
                return new String(stream.readAllBytes(), StandardCharsets.UTF_8).trim();
            } catch (IOException exception) {
                throw new AssertionError(exception);
            }
        }
    }

    @Implements(ListWatchFaceSlotsResponse.class)
    public static final class FakeSlots {
        @Implementation
        protected void __constructor__() {
        }

        @Implementation
        protected List<WatchFaceSlot> getInstalledWatchFaceSlots() {
            return FakeWatch.installed == null ? List.of() : List.of(Shadow.newInstanceOf(WatchFaceSlot.class));
        }
    }

    @Implements(WatchFaceSlot.class)
    public static final class FakeSlot {
        @Implementation
        protected void __constructor__() {
        }

        @Implementation
        protected String getPackageName() {
            return FakeWatch.installed;
        }

        @Implementation
        protected String getSlotId() {
            return "slot";
        }

        @Implementation
        protected List<String> getMetaDataValues(String name) {
            return name.equals("com.kebechet.watchious.watch_face") ? List.of(FakeWatch.fingerprint) : List.of();
        }
    }

    @Implements(WatchFacePushManager.SetActiveException.class)
    public static final class FakeRefusal {
        private int code;

        @Implementation
        protected void __constructor__(int code) {
            this.code = code;
        }

        @Implementation
        protected int getErrorCode() {
            return code;
        }
    }
}
