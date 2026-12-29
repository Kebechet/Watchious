package com.kebechet.watchious.glance;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.Bundle;
import android.os.OutcomeReceiver;
import android.os.ParcelFileDescriptor;
import android.os.ResultReceiver;
import android.util.Log;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.annotation.RequiresApi;

import com.google.wear.Sdk;
import com.google.wear.services.watchfaces.watchfacepush.WatchFacePushManager;
import com.google.wear.services.watchfaces.watchfacepush.WatchFaceSlot;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.Executor;

// The watch face that the build puts into the app's assets (WatchFaceCommand.cs in Watchious.Doctor). Wear OS installs it when it installs the
// app for the first time, and leaves the rest to the app: after an update of the app this receiver brings the new face too, or the app's next
// start does (WatchiousWatchFaceCheck.java).
// C# asks for the face's state and makes it the active one (WearOSWatchFace.cs).
// https://developer.android.com/training/wearables/watch-face-push/wear-os-app
public final class WatchiousWatchFace extends BroadcastReceiver {
    // For C#.
    static final int FAILED = -1;
    static final int NOT_INSTALLED = 0;
    static final int INSTALLED = 1;
    static final int ACTIVE = 2;
    static final String MESSAGE = "message";

    // Both are in the app's manifest, and the second is in the face's as well (WatchFaceFiles.cs).
    private static final String TOKEN = "com.google.android.wearable.marketplace.DEFAULT_WATCHFACE_VALIDATION_TOKEN";
    private static final String FINGERPRINT = "com.kebechet.watchious.watch_face";
    private static final String ASSET = "default_watchface.apk";
    private static final String TAG = "Watchious";
    private static final Executor DIRECTLY = Runnable::run;

    @Override
    public void onReceive(@NonNull Context context, @NonNull Intent intent) {
        if (Intent.ACTION_MY_PACKAGE_REPLACED.equals(intent.getAction()) && Build.VERSION.SDK_INT >= Build.VERSION_CODES.BAKLAVA) {
            update(context.getApplicationContext(), goAsync()::finish);
        }
    }

    // Once after each installation of the app. The user may have removed the face, so only the first check can add it: Wear OS leaves that to
    // an app that was there before it had a face.
    @RequiresApi(Build.VERSION_CODES.BAKLAVA)
    static void update(@NonNull Context app, @NonNull Runnable done) {
        // Which installation it was. Not in the backup, as another watch gets the face with the app.
        Path checked = app.getNoBackupFilesDir().toPath().resolve("watchious_watch_face");
        try {
            PackageInfo info = app.getPackageManager().getPackageInfo(app.getPackageName(), 0);
            byte[] installation = String.valueOf(info.lastUpdateTime).getBytes(StandardCharsets.UTF_8);
            boolean isFirstCheck = !Files.exists(checked);
            if (!isFirstCheck && Arrays.equals(Files.readAllBytes(checked), installation)) {
                done.run();
                return;
            }

            new Call(app, (state, message) -> {
                if (state != FAILED) {
                    try {
                        Files.write(checked, installation);
                    } catch (IOException exception) {
                        Log.w(TAG, exception);
                    }
                }

                done.run();
            }).update(isFirstCheck && info.firstInstallTime != info.lastUpdateTime);
        } catch (IOException | PackageManager.NameNotFoundException exception) {
            Log.w(TAG, exception);
            done.run();
        }
    }

    @RequiresApi(Build.VERSION_CODES.BAKLAVA)
    public static void getState(@NonNull Context app, @NonNull ResultReceiver receiver) {
        new Call(app, answerTo(receiver)).getState();
    }

    // Does nothing for a face that is there.
    @RequiresApi(Build.VERSION_CODES.BAKLAVA)
    public static void install(@NonNull Context app, @NonNull ResultReceiver receiver) {
        new Call(app, answerTo(receiver)).install();
    }

    // INSTALLED when the watch refuses: it lets an app do this once.
    @RequiresApi(Build.VERSION_CODES.BAKLAVA)
    public static void activate(@NonNull Context app, @NonNull ResultReceiver receiver) {
        new Call(app, answerTo(receiver)).activate();
    }

    @NonNull
    private static Answer answerTo(@NonNull ResultReceiver receiver) {
        return (state, message) -> {
            Bundle data = new Bundle();
            data.putString(MESSAGE, message);
            receiver.send(state, data);
        };
    }

    private interface Answer {
        void give(int state, @Nullable String message);
    }

    private interface Next<T> {
        void go(T result) throws Exception;
    }

    // Apart from the receiver, which older watches load as well.
    @RequiresApi(Build.VERSION_CODES.BAKLAVA)
    private static final class Call {
        private final Context app;
        private final Answer answer;
        private final WatchFacePushManager manager;
        private final String face;

        Call(@NonNull Context app, @NonNull Answer answer) {
            this.app = app;
            this.answer = answer;
            manager = Sdk.getWearManager(app, WatchFacePushManager.class);
            face = app.getPackageName() + ".watchfacepush.watchious";
        }

        void getState() {
            find(slot -> {
                if (slot == null) {
                    answer.give(NOT_INSTALLED, null);
                } else {
                    manager.isWatchFaceActive(face, DIRECTLY, then(isActive -> answer.give(isActive ? ACTIVE : INSTALLED, null)));
                }
            });
        }

        void install() {
            find(slot -> {
                if (slot != null) {
                    answer.give(INSTALLED, null);
                } else {
                    add();
                }
            });
        }

        void activate() {
            find(slot -> {
                if (slot == null) {
                    answer.give(NOT_INSTALLED, null);
                } else {
                    manager.setWatchFaceAsActive(slot.getSlotId(), DIRECTLY, new OutcomeReceiver<Void, WatchFacePushManager.SetActiveException>() {
                        @Override
                        public void onResult(Void result) {
                            answer.give(ACTIVE, null);
                        }

                        @Override
                        public void onError(@NonNull WatchFacePushManager.SetActiveException exception) {
                            if (exception.getErrorCode() == WatchFacePushManager.SetActiveException.SET_ACTIVE_MAXIMUM_ATTEMPTS_REACHED_ERROR) {
                                answer.give(INSTALLED, null);
                            } else {
                                fail(exception);
                            }
                        }
                    });
                }
            });
        }

        void update(boolean isNew) {
            find(slot -> {
                if (slot == null && isNew) {
                    add();
                } else if (slot == null || slot.getMetaDataValues(FINGERPRINT).contains(readFromManifest(FINGERPRINT))) {
                    answer.give(slot == null ? NOT_INSTALLED : INSTALLED, null);
                } else {
                    ParcelFileDescriptor file = open();
                    manager.updateWatchFace(slot.getSlotId(), file, readFromManifest(TOKEN), DIRECTLY, closing(file, updated -> answer.give(INSTALLED, null)));
                }
            });
        }

        private void add() throws IOException, PackageManager.NameNotFoundException {
            ParcelFileDescriptor file = open();
            manager.addWatchFace(file, readFromManifest(TOKEN), DIRECTLY, closing(file, added -> answer.give(INSTALLED, null)));
        }

        // Null when the watch doesn't have the face. A slot's id may be another one the next time.
        private void find(@NonNull Next<WatchFaceSlot> next) {
            try {
                manager.listWatchFaceSlots(DIRECTLY, then(response -> {
                    List<WatchFaceSlot> slots = response.getInstalledWatchFaceSlots();
                    next.go(slots.stream().filter(slot -> face.equals(slot.getPackageName())).findFirst().orElse(null));
                }));
            } catch (Exception exception) {
                fail(exception);
            }
        }

        // The watch's API would swallow whatever is thrown here, and nobody would get an answer.
        @NonNull
        private <T, E extends Throwable> OutcomeReceiver<T, E> then(@NonNull Next<T> next) {
            return new OutcomeReceiver<T, E>() {
                @Override
                public void onResult(T result) {
                    try {
                        next.go(result);
                    } catch (Throwable error) {
                        fail(error);
                    }
                }

                @Override
                public void onError(@NonNull E error) {
                    fail(error);
                }
            };
        }

        @NonNull
        private <T, E extends Throwable> OutcomeReceiver<T, E> closing(@NonNull ParcelFileDescriptor file, @NonNull Next<T> next) {
            OutcomeReceiver<T, E> then = then(next);
            return new OutcomeReceiver<T, E>() {
                @Override
                public void onResult(T result) {
                    close(file);
                    then.onResult(result);
                }

                @Override
                public void onError(@NonNull E error) {
                    close(file);
                    then.onError(error);
                }
            };
        }

        private void fail(@NonNull Throwable error) {
            Log.w(TAG, "The watch refused the app's watch face", error);
            answer.give(FAILED, error.toString());
        }

        // The watch reads the whole file, so it can't be a part of the app's APK.
        @NonNull
        private ParcelFileDescriptor open() throws IOException {
            File copy = new File(app.getCacheDir(), "watchious_" + ASSET);
            try (InputStream asset = app.getAssets().open(ASSET); OutputStream file = new FileOutputStream(copy)) {
                byte[] buffer = new byte[8192];
                for (int count = asset.read(buffer); count >= 0; count = asset.read(buffer)) {
                    file.write(buffer, 0, count);
                }
            }

            return ParcelFileDescriptor.open(copy, ParcelFileDescriptor.MODE_READ_ONLY);
        }

        private void close(@NonNull ParcelFileDescriptor file) {
            try {
                file.close();
            } catch (IOException exception) {
                Log.w(TAG, exception);
            }

            new File(app.getCacheDir(), "watchious_" + ASSET).delete();
        }

        @NonNull
        private String readFromManifest(@NonNull String name) throws PackageManager.NameNotFoundException {
            ApplicationInfo info = app.getPackageManager().getApplicationInfo(app.getPackageName(), PackageManager.GET_META_DATA);
            return info.metaData.getString(name, "");
        }
    }
}
