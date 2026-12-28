package com.kebechet.watchious.media;

import androidx.annotation.NonNull;
import androidx.annotation.OptIn;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.session.MediaSession;
import androidx.media3.session.MediaSessionService;

// Keeps the app running while it plays, in the foreground and with Media3's notification, which the watch turns into its own media
// controls. The player and its session belong to WatchiousMediaPlayer.
@OptIn(markerClass = UnstableApi.class)
public final class WatchiousMediaService extends MediaSessionService {
    @Override
    public void onCreate() {
        super.onCreate();
        // Stopped means over: without it the notification of the last sound stays.
        setShowNotificationForIdlePlayer(SHOW_NOTIFICATION_FOR_IDLE_PLAYER_NEVER);
        setListener(new Listener() {
            // Play from the background, as from a message of the phone.
            @Override
            public void onForegroundServiceStartNotAllowedException() {
                WatchiousMediaPlayer.refuse("Android lets an app begin to play only while it is on the screen.");
            }
        });
    }

    // Null, which refuses, when the watch starts the service of an app that has ended since: its queue is gone.
    @Override
    public MediaSession onGetSession(@NonNull MediaSession.ControllerInfo controller) {
        return WatchiousMediaPlayer.getSession();
    }
}
