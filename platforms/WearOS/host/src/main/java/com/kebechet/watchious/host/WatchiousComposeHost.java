package com.kebechet.watchious.host;

import android.app.Activity;
import android.content.Intent;
import android.view.View;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

// The public API that .NET binds. It is written in Java because the Compose compiler adds a `$stable` field to
// every Kotlin class, which the .NET binding generator warns about.
// It works with a plain android.app.Activity, so the .NET app's activity needs no AndroidX base class. It uses
// platform types only: a public class implementing an AndroidX interface would be dropped by the .NET binding
// generator, which cannot see the unbound AndroidX types.
public final class WatchiousComposeHost {
    private final ComposeHost host;

    public WatchiousComposeHost(@NonNull Activity activity) {
        host = new ComposeHost(activity);
    }

    @NonNull
    public View getView() {
        return host.getView();
    }

    // One batch of Watchious patches (protocol v3). Callable from any thread; batches apply in the order they
    // arrive.
    public void render(@NonNull byte[] patches) {
        host.render(patches);
    }

    // Tells the user that something failed, over the app's screen. The details, such as an exception, are for a debug
    // build; without them there is only a short message. Callable from any thread.
    public void showError(@Nullable String details) {
        host.showError(details);
    }

    // Goes back a page if there is one. For Activity.onBackPressed on Android 12L and older; newer versions
    // deliver the back button to the host directly.
    public boolean handleBack() {
        return host.handleBack();
    }

    // For Activity.onActivityResult. False when the host didn't start the activity that the result is from.
    public boolean handleActivityResult(int requestCode, @Nullable Intent data) {
        return host.handleActivityResult(requestCode, data);
    }

    public void setEventListener(@Nullable WatchiousEventListener listener) {
        host.setEventListener(listener);
    }

    // Whether the watch shows the dimmed always-on screen, where every page's background is black. .NET's
    // WearOSAmbientMode reports it.
    public void setAmbient(boolean isAmbient) {
        host.setAmbient(isAmbient);
    }

    // The system draws the dimmed screen again, about once a minute.
    public void updateAmbient() {
        host.updateAmbient();
    }
}
