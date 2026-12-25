package com.kebechet.watchious.health;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.ServiceConnection;
import android.content.SharedPreferences;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.util.Log;

import androidx.annotation.Nullable;
import androidx.annotation.RequiresApi;
import androidx.core.app.NotificationCompat;
import androidx.health.services.client.HealthServices;
import androidx.health.services.client.data.ExerciseInfo;
import androidx.health.services.client.data.ExerciseTrackedStatus;
import androidx.wear.ongoing.OngoingActivity;

import com.google.common.util.concurrent.ListenableFuture;

import java.util.concurrent.ExecutionException;

// Keeps the app running while the user is away from a running workout, as Wear OS requires for an exercise (a foreground service
// of type health, and also of type location for a workout with GPS), and shows an ongoing activity on the watch face that brings
// the user back.
//
// It has a process of its own, without .NET, so that the workout outlives the app's process. Health Services ends an exercise
// within a second when the app loses the permission for the heart rate or the location, and it has them only while it is on the
// screen or has this service. Android starts the app's process again, because this service is bound to
// WatchiousWorkoutAppService in it, and the app picks the exercise up with WatchiousHealthServices.recoverExercise. Health
// Services keeps what it measured in between.
public class WatchiousWorkoutService extends Service {
    private static final String CHANNEL_ID = "watchious_workout";
    private static final int NOTIFICATION_ID = 7301;
    // The page to open, which the app's activity reads (WatchiousActivity.RouteExtra).
    private static final String ROUTE_EXTRA = "watchious_route";
    private static final String USES_LOCATION_EXTRA = "usesLocation";
    private static final String CHANNEL_NAME_EXTRA = "channelName";
    private static final String TEXT_EXTRA = "text";
    // A little more than the five minutes after which Health Services ends an exercise whose app doesn't listen
    // (AUTO_END_MISSING_LISTENER).
    private static final long APP_GONE_CHECK_MILLISECONDS = 330_000;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable checkExercise = this::checkExercise;
    private final ServiceConnection app = new ServiceConnection() {
        @Override
        public void onServiceConnected(ComponentName name, IBinder service) {
            handler.removeCallbacks(checkExercise);
        }

        // Android starts it again by itself, unless it keeps crashing.
        @Override
        public void onServiceDisconnected(ComponentName name) {
            handler.postDelayed(checkExercise, APP_GONE_CHECK_MILLISECONDS);
        }
    };
    private boolean isForeground;

    // Not startForegroundService, which Android refuses to an app in the background, as one is whose process was started again.
    static void start(
        Context context,
        Class<? extends WatchiousWorkoutService> service,
        @Nullable String route,
        boolean usesLocation,
        @Nullable String channelName,
        @Nullable String text) {
        try {
            context.startService(new Intent(context, service)
                .putExtra(ROUTE_EXTRA, route)
                .putExtra(USES_LOCATION_EXTRA, usesLocation)
                .putExtra(CHANNEL_NAME_EXTRA, channelName)
                .putExtra(TEXT_EXTRA, text));
        } catch (IllegalStateException exception) {
            Log.w("Watchious", "The workout goes on without its service: " + exception.getMessage());
        }
    }

    static void stop(Context context, Class<? extends WatchiousWorkoutService> service) {
        context.stopService(new Intent(context, service));
    }

    @Override
    public void onCreate() {
        super.onCreate();
        bindService(new Intent(this, WatchiousWorkoutAppService.class), app, Context.BIND_AUTO_CREATE | Context.BIND_IMPORTANT);
    }

    @Override
    public void onDestroy() {
        handler.removeCallbacks(checkExercise);
        unbindService(app);
        super.onDestroy();
    }

    @Override
    public int onStartCommand(@Nullable Intent intent, int flags, int startId) {
        // Android starts a service whose process died again without the intent.
        SharedPreferences saved = getSharedPreferences("watchious_workout_service", MODE_PRIVATE);
        if (intent != null) {
            saved.edit()
                .putString(ROUTE_EXTRA, intent.getStringExtra(ROUTE_EXTRA))
                .putBoolean(USES_LOCATION_EXTRA, intent.getBooleanExtra(USES_LOCATION_EXTRA, false))
                .putString(CHANNEL_NAME_EXTRA, intent.getStringExtra(CHANNEL_NAME_EXTRA))
                .putString(TEXT_EXTRA, intent.getStringExtra(TEXT_EXTRA))
                .apply();
        }
        String route = saved.getString(ROUTE_EXTRA, null);
        boolean usesLocation = saved.getBoolean(USES_LOCATION_EXTRA, false);

        NotificationManager notifications = getSystemService(NotificationManager.class);
        notifications.createNotificationChannel(
            new NotificationChannel(
                CHANNEL_ID, saved.getString(CHANNEL_NAME_EXTRA, "Workout"), NotificationManager.IMPORTANCE_DEFAULT));

        // Its own identifier: Android takes PendingIntents that differ only in their extras for the same one.
        Intent launch = getPackageManager().getLaunchIntentForPackage(getPackageName())
            .setIdentifier(CHANNEL_ID)
            .putExtra(ROUTE_EXTRA, route);
        PendingIntent open = PendingIntent.getActivity(
            this, 0, launch, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
        int icon = getSmallIcon();
        NotificationCompat.Builder notification = new NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(icon)
            .setContentTitle(getApplicationInfo().loadLabel(getPackageManager()))
            .setContentText(saved.getString(TEXT_EXTRA, "Workout in progress"))
            .setContentIntent(open)
            .setOngoing(true)
            .setCategory(NotificationCompat.CATEGORY_WORKOUT)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC);
        new OngoingActivity.Builder(this, NOTIFICATION_ID, notification)
            .setStaticIcon(icon)
            .setTouchIntent(open)
            .build()
            .apply(this);

        if (isForeground) {
            // Started again by an app in the background, it would lose its permissions.
            notifications.notify(NOTIFICATION_ID, notification.build());
            return START_STICKY;
        }
        try {
            // The health type exists from Android 14; before, the manifest's type applies.
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
                startForeground(NOTIFICATION_ID, notification.build());
            } else if (!usesLocation || !startWithLocation(notification.build())) {
                startForeground(NOTIFICATION_ID, notification.build(), ServiceInfo.FOREGROUND_SERVICE_TYPE_HEALTH);
            }
        } catch (SecurityException | IllegalStateException exception) {
            // The user took the permission for workouts away, for which Android ended this process and started it again, or the
            // app is in the background.
            Log.w("Watchious", "The workout goes on without its service: " + exception.getMessage());
            stopSelf();
            return START_NOT_STICKY;
        }
        isForeground = true;
        return START_STICKY;
    }

    // In Java, as this process has no .NET. WearOSSmallIcon.cs of the host picks the icon in the same way.
    private int getSmallIcon() {
        int shape = getResources().getIdentifier("watchious_notification_icon", "drawable", getPackageName());
        if (shape != 0) {
            return shape;
        }
        return getApplicationInfo().icon != 0 ? getApplicationInfo().icon : android.R.drawable.ic_media_play;
    }

    // The app's process is gone and didn't come back, so nothing would stop this service.
    private void checkExercise() {
        ListenableFuture<ExerciseInfo> future = HealthServices.getClient(this).getExerciseClient().getCurrentExerciseInfoAsync();
        future.addListener(() -> {
            boolean isRunning = false;
            try {
                isRunning = future.get().getExerciseTrackedStatus() == ExerciseTrackedStatus.OWNED_EXERCISE_IN_PROGRESS;
            } catch (ExecutionException exception) {
                Log.w("Watchious", "Health Services didn't tell whether the workout still runs.", exception);
            } catch (InterruptedException exception) {
                Thread.currentThread().interrupt();
            }
            if (isRunning) {
                handler.postDelayed(checkExercise, APP_GONE_CHECK_MILLISECONDS);
            } else {
                stopSelf();
            }
        }, getMainExecutor());
    }

    // Android refuses the location type while the app is in the background, or when the user has taken the permission away:
    // https://developer.android.com/develop/background-work/services/fgs/restrictions-bg-start#wiu-restrictions
    // The workout goes on without its route then.
    @RequiresApi(Build.VERSION_CODES.UPSIDE_DOWN_CAKE)
    private boolean startWithLocation(Notification notification) {
        try {
            startForeground(
                NOTIFICATION_ID,
                notification,
                ServiceInfo.FOREGROUND_SERVICE_TYPE_HEALTH | ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION);
            return true;
        } catch (SecurityException exception) {
            Log.w("Watchious", "The workout goes on without location: " + exception.getMessage());
            return false;
        }
    }

    @Nullable
    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }
}
