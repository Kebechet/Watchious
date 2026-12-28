package com.kebechet.watchious.media;

import android.app.PendingIntent;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.annotation.OptIn;
import androidx.media3.common.AudioAttributes;
import androidx.media3.common.C;
import androidx.media3.common.MediaItem;
import androidx.media3.common.MediaMetadata;
import androidx.media3.common.PlaybackException;
import androidx.media3.common.PlaybackParameters;
import androidx.media3.common.Player;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.datasource.DefaultDataSource;
import androidx.media3.datasource.DefaultHttpDataSource;
import androidx.media3.exoplayer.ExoPlayer;
import androidx.media3.exoplayer.Renderer;
import androidx.media3.exoplayer.audio.MediaCodecAudioRenderer;
import androidx.media3.exoplayer.mediacodec.MediaCodecSelector;
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory;
import androidx.media3.session.CommandButton;
import androidx.media3.session.MediaController;
import androidx.media3.session.MediaSession;
import androidx.media3.session.SessionToken;

import com.google.common.collect.ImmutableList;
import com.google.common.util.concurrent.ListenableFuture;

import java.util.ArrayList;
import java.util.List;

// Media3's ExoPlayer with a media session, for AndroidMedia.cs. Any thread may call it, and the listener is called on the main one.
@OptIn(markerClass = UnstableApi.class)
public final class WatchiousMediaPlayer {
    public interface Listener {
        // request is the number of the last setQueue or seekTo, state a Watchious.Media.MediaPlayerState, and the times are milliseconds.
        // duration is -1 while the watch doesn't know it.
        void onChanged(int request, int state, int index, long position, long duration);

        // It is at the queue's beginning again.
        void onEnded(int request);

        void onFailed(int request, @NonNull String message);

        void onRefused(int request, @NonNull String reason);
    }

    // The numbers of Watchious.Media.MediaPlayerState.
    private static final int NONE = 0;
    private static final int OPENING = 1;
    private static final int BUFFERING = 2;
    private static final int PLAYING = 3;
    private static final int PAUSED = 4;
    private static final int STOPPED = 5;
    private static final int FAILED = 6;

    // Read by the service, which the watch creates.
    @Nullable
    private static WatchiousMediaPlayer current;

    private final Handler main = new Handler(Looper.getMainLooper());
    private final Context context;
    private final Listener listener;

    // On the main thread only, from the first queue on.
    private ExoPlayer player;
    private SessionPlayer sessionPlayer;
    private MediaSession session;
    private OutputPicker outputPicker;
    @Nullable
    private ListenableFuture<MediaController> service;
    private int request;
    // Whether the current item has played or could have.
    private boolean isOpened;

    public WatchiousMediaPlayer(@NonNull Context context, @NonNull Listener listener) {
        this.context = context.getApplicationContext();
        this.listener = listener;
    }

    @Nullable
    static MediaSession getSession() {
        return current == null ? null : current.session;
    }

    static void refuse(@NonNull String reason) {
        if (current != null) {
            current.player.pause();
            current.listener.onRefused(current.request, reason);
        }
    }

    // titles, artists and artworks have null where the app says nothing.
    public void setQueue(
        int request, @NonNull String[] sources, @NonNull String[] titles, @NonNull String[] artists, @NonNull String[] artworks,
        int index, long position) {
        List<MediaItem> items = new ArrayList<>();
        for (int i = 0; i < sources.length; i++) {
            items.add(new MediaItem.Builder()
                .setMediaId(Integer.toString(i))
                .setUri(sources[i])
                .setMediaMetadata(new MediaMetadata.Builder()
                    .setTitle(titles[i])
                    .setArtist(artists[i])
                    .setArtworkUri(artworks[i] == null ? null : Uri.parse(artworks[i]))
                    .build())
                .build());
        }
        main.post(() -> {
            create();
            // Told with the old number, as it has the old queue's index.
            halt();
            this.request = request;
            player.setMediaItems(items, items.isEmpty() ? 0 : index, position);
        });
    }

    public void play() {
        main.post(() -> {
            if (player == null || player.getMediaItemCount() == 0) {
                return;
            }
            connectService();
            if (player.getPlaybackState() == Player.STATE_IDLE) {
                player.prepare();
            }
            if (outputPicker.isWaiting()) {
                outputPicker.openOutputs();
            }
            player.play();
        });
    }

    public void pause() {
        main.post(() -> {
            if (player != null) {
                player.pause();
            }
        });
    }

    public void stop() {
        main.post(() -> {
            if (player != null) {
                halt();
                player.seekTo(0);
            }
        });
    }

    public void seekTo(int request, int index, long position) {
        main.post(() -> {
            this.request = Math.max(this.request, request);
            if (player != null && index < player.getMediaItemCount()) {
                player.seekTo(index, position);
                tell();
            }
        });
    }

    // skipInterval in milliseconds, or 0 for headphones that go to the next and the previous item.
    public void apply(float speed, boolean isLooping, long skipInterval) {
        main.post(() -> {
            create();
            player.setPlaybackParameters(new PlaybackParameters(speed));
            player.setRepeatMode(isLooping ? Player.REPEAT_MODE_ALL : Player.REPEAT_MODE_OFF);
            sessionPlayer.setSkipInterval(skipInterval);
            session.setMediaButtonPreferences(getButtons(skipInterval));
        });
    }

    public void release() {
        main.post(() -> {
            if (player == null) {
                return;
            }
            halt();
            session.release();
            player.release();
            player = null;
            if (current == this) {
                current = null;
            }
        });
    }

    private void create() {
        if (player != null) {
            return;
        }
        // Podcasts are often moved from one host to another, also from http to https.
        DefaultHttpDataSource.Factory http = new DefaultHttpDataSource.Factory().setAllowCrossProtocolRedirects(true);
        player = new ExoPlayer.Builder(context,
            // Only for sound, so that R8 drops everything for pictures.
            (handler, video, audio, text, metadata) -> new Renderer[] {
                new MediaCodecAudioRenderer(context, MediaCodecSelector.DEFAULT, handler, audio),
            })
            .setMediaSourceFactory(new DefaultMediaSourceFactory(new DefaultDataSource.Factory(context, http)))
            .setAudioAttributes(new AudioAttributes.Builder().setUsage(C.USAGE_MEDIA).setContentType(C.AUDIO_CONTENT_TYPE_MUSIC).build(), true)
            .setHandleAudioBecomingNoisy(true)
            .setWakeMode(C.WAKE_MODE_NETWORK)
            .setSuppressPlaybackOnUnsuitableOutput(true)
            .build();
        outputPicker = new OutputPicker(context, player);
        player.addListener(outputPicker);
        player.addListener(new PlayerListener());
        sessionPlayer = new SessionPlayer(player);

        MediaSession.Builder builder = new MediaSession.Builder(context, sessionPlayer);
        Intent app = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        if (app != null) {
            builder.setSessionActivity(PendingIntent.getActivity(context, 0, app, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT));
        }
        session = builder.build();
        current = this;
    }

    // A controller binds the service, and Media3 turns it into a foreground service while something plays.
    private void connectService() {
        if (service == null) {
            service = new MediaController.Builder(context, new SessionToken(context, new ComponentName(context, WatchiousMediaService.class))).buildAsync();
        }
    }

    // Media3 takes its notification away then, and the service ends.
    private void halt() {
        player.pause();
        player.stop();
        if (service != null) {
            MediaController.releaseFuture(service);
            service = null;
        }
    }

    private static List<CommandButton> getButtons(long skipInterval) {
        if (skipInterval == 0) {
            return ImmutableList.of();
        }
        return ImmutableList.of(
            new CommandButton.Builder(getIcon(skipInterval,
                    CommandButton.ICON_SKIP_BACK_5, CommandButton.ICON_SKIP_BACK_10, CommandButton.ICON_SKIP_BACK_15, CommandButton.ICON_SKIP_BACK_30,
                    CommandButton.ICON_SKIP_BACK))
                .setPlayerCommand(Player.COMMAND_SEEK_BACK)
                .setSlots(CommandButton.SLOT_BACK)
                .build(),
            new CommandButton.Builder(getIcon(skipInterval,
                    CommandButton.ICON_SKIP_FORWARD_5, CommandButton.ICON_SKIP_FORWARD_10, CommandButton.ICON_SKIP_FORWARD_15,
                    CommandButton.ICON_SKIP_FORWARD_30, CommandButton.ICON_SKIP_FORWARD))
                .setPlayerCommand(Player.COMMAND_SEEK_FORWARD)
                .setSlots(CommandButton.SLOT_FORWARD)
                .build());
    }

    private static int getIcon(long skipInterval, int five, int ten, int fifteen, int thirty, int other) {
        return skipInterval == 5_000 ? five : skipInterval == 10_000 ? ten : skipInterval == 15_000 ? fifteen : skipInterval == 30_000 ? thirty : other;
    }

    private void tell() {
        // The end tells itself.
        if (player.getPlaybackState() == Player.STATE_ENDED) {
            return;
        }
        long duration = player.getDuration();
        listener.onChanged(
            request, getState(), player.getCurrentMediaItemIndex(), player.getCurrentPosition(), duration == C.TIME_UNSET ? -1 : duration);
    }

    private int getState() {
        if (player.getPlayerError() != null) {
            return FAILED;
        }
        switch (player.getPlaybackState()) {
            case Player.STATE_BUFFERING:
                return !player.getPlayWhenReady() ? PAUSED : isOpened ? BUFFERING : OPENING;
            case Player.STATE_READY:
                return player.isPlaying() ? PLAYING : PAUSED;
            default:
                return player.getMediaItemCount() == 0 ? NONE : STOPPED;
        }
    }

    private final class PlayerListener implements Player.Listener {
        @Override
        public void onMediaItemTransition(@Nullable MediaItem item, int reason) {
            isOpened = false;
        }

        @Override
        public void onPlaybackStateChanged(int state) {
            isOpened |= state == Player.STATE_READY;
            if (state == Player.STATE_IDLE) {
                isOpened = false;
            } else if (state == Player.STATE_ENDED) {
                int ended = request;
                // Not in the middle of ExoPlayer's own events.
                main.post(() -> {
                    if (player != null && ended == request && player.getPlaybackState() == Player.STATE_ENDED) {
                        halt();
                        player.seekTo(0, 0);
                        listener.onEnded(request);
                    }
                });
            }
        }

        @Override
        public void onPlayerError(@NonNull PlaybackException error) {
            Throwable cause = error.getCause();
            listener.onFailed(request, error.getErrorCodeName() + (cause == null || cause.getMessage() == null ? "" : ": " + cause.getMessage()));
        }

        @Override
        public void onEvents(@NonNull Player source, @NonNull Player.Events events) {
            if (player == null || !events.containsAny(
                Player.EVENT_PLAYBACK_STATE_CHANGED, Player.EVENT_PLAY_WHEN_READY_CHANGED, Player.EVENT_IS_PLAYING_CHANGED,
                Player.EVENT_MEDIA_ITEM_TRANSITION, Player.EVENT_POSITION_DISCONTINUITY, Player.EVENT_TIMELINE_CHANGED,
                Player.EVENT_PLAYBACK_PARAMETERS_CHANGED, Player.EVENT_PLAYER_ERROR)) {
                return;
            }
            tell();
        }
    }
}
