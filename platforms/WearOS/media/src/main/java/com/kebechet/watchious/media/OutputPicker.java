package com.kebechet.watchious.media;

import android.annotation.SuppressLint;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ApplicationInfo;
import android.content.pm.ResolveInfo;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;

import androidx.annotation.NonNull;
import androidx.annotation.OptIn;
import androidx.media3.common.Player;
import androidx.media3.common.util.UnstableApi;

// Without headphones ExoPlayer waits on a watch (setSuppressPlaybackOnUnsuitableOutput). This opens the watch's list of outputs, as
// WearUnsuitableOutputPlaybackSuppressionResolverListener in media3-ui, which would bring RecyclerView and all of its pictures, and
// which pauses until there is an output. Here the player goes on waiting, because the service has to come to the foreground now: once
// the list covers the app, Android soon refuses that.
@OptIn(markerClass = UnstableApi.class)
final class OutputPicker implements Player.Listener {
    // For so long the user may look for the headphones.
    private static final long PATIENCE = 5 * 60 * 1000;

    private final Handler main = new Handler(Looper.getMainLooper());
    private final Context context;
    private final Player player;
    private final Runnable giveUp;
    private boolean isWaiting;
    // Since it began to play.
    private boolean hasPlayed;

    OutputPicker(@NonNull Context context, @NonNull Player player) {
        this.context = context;
        this.player = player;
        giveUp = player::pause;
    }

    boolean isWaiting() {
        return isWaiting;
    }

    @Override
    public void onEvents(@NonNull Player player, @NonNull Player.Events events) {
        hasPlayed = player.getPlayWhenReady() && (hasPlayed || player.isPlaying());
        boolean isWaiting = player.getPlayWhenReady()
            && player.getPlaybackSuppressionReason() == Player.PLAYBACK_SUPPRESSION_REASON_UNSUITABLE_AUDIO_OUTPUT;
        if (isWaiting == this.isWaiting) {
            return;
        }

        this.isWaiting = isWaiting;
        main.removeCallbacks(giveUp);
        if (isWaiting && hasPlayed) {
            // The headphones went away.
            player.pause();
        } else if (isWaiting) {
            main.postDelayed(giveUp, PATIENCE);
            openOutputs();
        }
    }

    void openOutputs() {
        // Wear OS 5 and later have the list, older ones only the Bluetooth settings.
        Intent outputs = new Intent("com.android.settings.panel.action.MEDIA_OUTPUT")
            .putExtra("com.android.settings.panel.extra.PACKAGE_NAME", context.getPackageName());
        Intent bluetooth = new Intent(Settings.ACTION_BLUETOOTH_SETTINGS)
            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TASK)
            .putExtra("EXTRA_CLOSE_ON_CONNECT", true)
            .putExtra("EXTRA_CONNECTION_ONLY", true)
            // Only devices for audio.
            .putExtra("android.bluetooth.devicepicker.extra.FILTER_TYPE", 1);
        if (!open(outputs)) {
            open(bluetooth);
        }
    }

    // Only an app of the watch itself, since any app could answer these.
    @SuppressLint("QueryPermissionsNeeded")
    private boolean open(Intent intent) {
        for (ResolveInfo app : context.getPackageManager().queryIntentActivities(intent, 0)) {
            if ((app.activityInfo.applicationInfo.flags & ApplicationInfo.FLAG_SYSTEM) != 0) {
                intent.setComponent(new ComponentName(app.activityInfo.packageName, app.activityInfo.name));
                context.startActivity(intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
                return true;
            }
        }
        return false;
    }
}
