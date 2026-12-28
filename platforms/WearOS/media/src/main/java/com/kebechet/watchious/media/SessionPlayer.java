package com.kebechet.watchious.media;

import androidx.annotation.NonNull;
import androidx.annotation.OptIn;
import androidx.media3.common.C;
import androidx.media3.common.ForwardingSimpleBasePlayer;
import androidx.media3.common.Player;
import androidx.media3.common.util.UnstableApi;

import com.google.common.util.concurrent.Futures;
import com.google.common.util.concurrent.ListenableFuture;

// What the watch's media controls and headphones turn. With a skip interval, as for a podcast, their "next" and "previous" go on and
// back by it, also in the last item, where ExoPlayer takes no "next".
@OptIn(markerClass = UnstableApi.class)
final class SessionPlayer extends ForwardingSimpleBasePlayer {
    private long skipInterval;

    SessionPlayer(@NonNull Player player) {
        super(player);
    }

    // In milliseconds, or 0 for none.
    void setSkipInterval(long skipInterval) {
        this.skipInterval = skipInterval;
        invalidateState();
    }

    @NonNull
    @Override
    protected State getState() {
        State state = super.getState();
        if (skipInterval == 0 || state.timeline.isEmpty()) {
            return state;
        }
        return state.buildUpon()
            .setAvailableCommands(state.availableCommands.buildUpon()
                .addAll(COMMAND_SEEK_TO_NEXT, COMMAND_SEEK_TO_PREVIOUS, COMMAND_SEEK_FORWARD, COMMAND_SEEK_BACK)
                .build())
            .setSeekForwardIncrementMs(skipInterval)
            .setSeekBackIncrementMs(skipInterval)
            .build();
    }

    @NonNull
    @Override
    protected ListenableFuture<?> handleSeek(int index, long position, @Player.Command int command) {
        if (skipInterval == 0) {
            return super.handleSeek(index, position, command);
        }
        switch (command) {
            case COMMAND_SEEK_TO_NEXT:
            case COMMAND_SEEK_FORWARD:
                skip(skipInterval);
                return Futures.immediateVoidFuture();
            case COMMAND_SEEK_TO_PREVIOUS:
            case COMMAND_SEEK_BACK:
                skip(-skipInterval);
                return Futures.immediateVoidFuture();
            default:
                return super.handleSeek(index, position, command);
        }
    }

    private void skip(long interval) {
        Player player = getPlayer();
        long position = Math.max(0, player.getCurrentPosition() + interval);
        long duration = player.getDuration();
        player.seekTo(duration == C.TIME_UNSET ? position : Math.min(position, duration));
    }
}
