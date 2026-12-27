package com.kebechet.watchious.glance;

import android.content.Context;
import android.graphics.Bitmap;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import com.kebechet.watchious.host.WatchiousIcons;

import org.json.JSONException;
import org.json.JSONObject;

// The icon of a complication, a card, a row or a button: GlanceDataElement.cs. It is either one of the app's images or a bitmap.
final class GlanceIcon {
    @Nullable private final String icon;
    @Nullable private final String materialIcon;
    @Nullable private final String image;

    private GlanceIcon(@Nullable String icon, @Nullable String materialIcon, @Nullable String image) {
        this.icon = icon;
        this.materialIcon = materialIcon;
        this.image = image;
    }

    // Null for one without an icon.
    @Nullable
    static GlanceIcon read(@NonNull JSONObject json) throws JSONException {
        GlanceIcon icon = new GlanceIcon(
            GlanceJson.readString(json, "icon"), GlanceJson.readString(json, "materialIcon"), GlanceJson.readString(json, "image"));
        return icon.icon != null || icon.materialIcon != null || icon.image != null ? icon : null;
    }

    // 0 for an icon that isn't one of the app's images.
    int getDrawable(@NonNull Context context) {
        return image != null ? getDrawable(context, image) : 0;
    }

    // Null for a name that nothing has.
    @Nullable
    Bitmap draw(@NonNull Context context, int pixels) {
        return WatchiousIcons.draw(context, icon, materialIcon, pixels);
    }

    // The app's own one-colored icon, chosen as in WearOSSmallIcon.cs of the host.
    static int getAppDrawable(@NonNull Context context) {
        int shape = getDrawable(context, "watchious_notification_icon");
        int launcher = context.getApplicationInfo().icon;
        return shape != 0 ? shape : launcher != 0 ? launcher : android.R.drawable.ic_dialog_info;
    }

    private static int getDrawable(@NonNull Context context, @NonNull String name) {
        return context.getResources().getIdentifier(name, "drawable", context.getPackageName());
    }
}
