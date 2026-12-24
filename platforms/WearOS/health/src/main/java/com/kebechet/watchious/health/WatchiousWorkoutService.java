package com.kebechet.watchious.health;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.IBinder;
import android.util.Log;

import androidx.annotation.Nullable;
import androidx.annotation.RequiresApi;
import androidx.core.app.NotificationCompat;
import androidx.wear.ongoing.OngoingActivity;

// Keeps the app's process running while the user is away from a running workout, as Wear OS requires for an exercise
// (a foreground service of type health, and also of type location for a workout with GPS), and shows an ongoing activity on the watch face that brings the user back.
public final class WatchiousWorkoutService extends Service {
    private static final String CHANNEL_ID = "watchious_workout";
    private static final int NOTIFICATION_ID = 7301;
    // The page to open, which the app's activity reads (WatchiousActivity.RouteExtra).
    private static final String ROUTE_EXTRA = "watchious_route";
    private static final String USES_LOCATION_EXTRA = "usesLocation";

    static void start(Context context, @Nullable String route, boolean usesLocation) {
        context.startForegroundService(new Intent(context, WatchiousWorkoutService.class)
            .putExtra(ROUTE_EXTRA, route)
            .putExtra(USES_LOCATION_EXTRA, usesLocation));
    }

    static void stop(Context context) {
        context.stopService(new Intent(context, WatchiousWorkoutService.class));
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        NotificationManager notifications = getSystemService(NotificationManager.class);
        notifications.createNotificationChannel(
            new NotificationChannel(CHANNEL_ID, "Workout", NotificationManager.IMPORTANCE_DEFAULT));

        // Its own identifier: Android takes PendingIntents that differ only in their extras for the same one.
        Intent launch = getPackageManager().getLaunchIntentForPackage(getPackageName())
            .setIdentifier(CHANNEL_ID)
            .putExtra(ROUTE_EXTRA, intent.getStringExtra(ROUTE_EXTRA));
        PendingIntent open = PendingIntent.getActivity(
            this, 0, launch, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
        int icon = getApplicationInfo().icon != 0 ? getApplicationInfo().icon : android.R.drawable.ic_media_play;
        NotificationCompat.Builder notification = new NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(icon)
            .setContentTitle(getApplicationInfo().loadLabel(getPackageManager()))
            .setContentText("Workout in progress")
            .setContentIntent(open)
            .setOngoing(true)
            .setCategory(NotificationCompat.CATEGORY_WORKOUT)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC);
        new OngoingActivity.Builder(this, NOTIFICATION_ID, notification)
            .setStaticIcon(icon)
            .setTouchIntent(open)
            .build()
            .apply(this);

        // The health type exists from Android 14; before, the manifest's type applies.
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(NOTIFICATION_ID, notification.build());
        } else if (!intent.getBooleanExtra(USES_LOCATION_EXTRA, false) || !startWithLocation(notification.build())) {
            startForeground(NOTIFICATION_ID, notification.build(), ServiceInfo.FOREGROUND_SERVICE_TYPE_HEALTH);
        }
        return START_NOT_STICKY;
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
