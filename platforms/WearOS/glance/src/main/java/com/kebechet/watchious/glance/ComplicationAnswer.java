package com.kebechet.watchious.glance;

import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.drawable.Icon;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.wear.watchface.complications.data.ComplicationData;
import androidx.wear.watchface.complications.data.ComplicationText;
import androidx.wear.watchface.complications.data.ComplicationType;
import androidx.wear.watchface.complications.data.CountDownTimeReference;
import androidx.wear.watchface.complications.data.CountUpTimeReference;
import androidx.wear.watchface.complications.data.GoalProgressComplicationData;
import androidx.wear.watchface.complications.data.LongTextComplicationData;
import androidx.wear.watchface.complications.data.MonochromaticImage;
import androidx.wear.watchface.complications.data.MonochromaticImageComplicationData;
import androidx.wear.watchface.complications.data.NoDataComplicationData;
import androidx.wear.watchface.complications.data.PlainComplicationText;
import androidx.wear.watchface.complications.data.RangedValueComplicationData;
import androidx.wear.watchface.complications.data.ShortTextComplicationData;
import androidx.wear.watchface.complications.data.TimeDifferenceComplicationText;
import androidx.wear.watchface.complications.data.TimeDifferenceStyle;
import androidx.wear.watchface.complications.datasource.ComplicationDataTimeline;
import androidx.wear.watchface.complications.datasource.TimeInterval;
import androidx.wear.watchface.complications.datasource.TimelineEntry;

import com.kebechet.watchious.host.WatchiousIcons;

import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;

// The form in which a watch face gets a complication's entries.
final class ComplicationAnswer {
    // Read by .NET's WatchiousActivity.
    private static final String ROUTE_EXTRA = "watchious_route";
    // A watch face draws it at 24 dp or a little larger.
    private static final int ICON_PIXELS = 96;
    // The last entry has no end.
    private static final Duration FOREVER = Duration.ofDays(3650);

    private final Context context;
    private final String id;
    private final String label;
    private final ComplicationType type;

    ComplicationAnswer(@NonNull Context context, @NonNull String id, @NonNull String label, @NonNull ComplicationType type) {
        this.context = context;
        this.id = id;
        this.label = label;
        this.type = type;
    }

    // The one that is shown at this time, for an old watch face, and all with their times for one that knows timelines.
    @NonNull
    ComplicationDataTimeline createTimeline(@NonNull List<ComplicationEntry> entries, @NonNull Instant now) {
        ComplicationData shown = null;
        List<TimelineEntry> later = new ArrayList<>();
        for (int i = 0; i < entries.size(); i++) {
            ComplicationEntry entry = entries.get(i);
            ComplicationData data = create(entry);
            Instant end = i + 1 < entries.size() ? entries.get(i + 1).start : null;
            if (entry.start == null || !entry.start.isAfter(now)) {
                shown = data;
            } else {
                later.add(new TimelineEntry(new TimeInterval(entry.start, end != null ? end : entry.start.plus(FOREVER)), data));
            }
        }
        return new ComplicationDataTimeline(shown != null ? shown : new NoDataComplicationData(), later);
    }

    // Before the app has ever run. A tap opens it.
    @NonNull
    ComplicationData createEmpty() {
        ComplicationText text = plain("--");
        ComplicationText description = plain(label + ": --");
        PendingIntent tap = createTap(null);
        MonochromaticImage icon = createImage(null, null, null);
        if (type == ComplicationType.LONG_TEXT) {
            return new LongTextComplicationData.Builder(text, description).setTitle(plain(label)).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.RANGED_VALUE) {
            return new RangedValueComplicationData.Builder(0, 0, 1, description).setText(text).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.GOAL_PROGRESS) {
            return new GoalProgressComplicationData.Builder(0, 1, description).setText(text).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.MONOCHROMATIC_IMAGE) {
            return new MonochromaticImageComplicationData.Builder(icon, description).setTapAction(tap).build();
        }
        return new ShortTextComplicationData.Builder(text, description).setMonochromaticImage(icon).setTapAction(tap).build();
    }

    @NonNull
    ComplicationData create(@NonNull ComplicationEntry entry) {
        ComplicationText text = createText(entry.text);
        ComplicationText title = entry.title != null ? createText(entry.title) : null;
        MonochromaticImage icon = hasIcon(entry) ? createImage(entry.icon, entry.materialIcon, entry.image) : null;
        ComplicationText description = createDescription(entry);
        PendingIntent tap = createTap(entry.route);
        if (type == ComplicationType.LONG_TEXT) {
            ComplicationText longText = entry.longText != null ? createText(entry.longText) : text;
            return new LongTextComplicationData.Builder(longText, description).setTitle(title).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.RANGED_VALUE) {
            double value = entry.value != null ? entry.value : entry.from;
            return new RangedValueComplicationData.Builder(
                    (float) Math.min(Math.max(value, entry.from), entry.through), (float) entry.from, (float) entry.through, description)
                .setText(text).setTitle(title).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.GOAL_PROGRESS) {
            double value = entry.value != null ? entry.value : 0;
            return new GoalProgressComplicationData.Builder((float) Math.max(value, 0), (float) entry.through, description)
                .setText(text).setTitle(title).setMonochromaticImage(icon).setTapAction(tap).build();
        }
        if (type == ComplicationType.MONOCHROMATIC_IMAGE) {
            return new MonochromaticImageComplicationData.Builder(icon != null ? icon : createImage(null, null, null), description)
                .setTapAction(tap).build();
        }
        return new ShortTextComplicationData.Builder(text, description).setTitle(title).setMonochromaticImage(icon).setTapAction(tap).build();
    }

    // The texts themselves for a time, which TalkBack then reads as it is.
    @NonNull
    private ComplicationText createDescription(@NonNull ComplicationEntry entry) {
        if (entry.description != null) {
            return plain(entry.description);
        }
        ComplicationEntry.Text text = entry.longText != null ? entry.longText : entry.text;
        if (isTime(text)) {
            return createText(text);
        }
        String title = entry.title != null && !isTime(entry.title) ? entry.title.text : label;
        return plain(title + ": " + text.text);
    }

    private static boolean isTime(@NonNull ComplicationEntry.Text text) {
        return text.end != null || text.start != null;
    }

    @NonNull
    private static ComplicationText createText(@NonNull ComplicationEntry.Text text) {
        if (!isTime(text)) {
            return plain(text.text);
        }
        TimeDifferenceComplicationText.Builder time = text.end != null
            ? new TimeDifferenceComplicationText.Builder(TimeDifferenceStyle.STOPWATCH, new CountDownTimeReference(text.end))
            : new TimeDifferenceComplicationText.Builder(TimeDifferenceStyle.STOPWATCH, new CountUpTimeReference(text.start));
        return time.setText(text.text.replace("^", "^^").replace("{0}", "^1")).build();
    }

    @NonNull
    private static ComplicationText plain(@NonNull String text) {
        return new PlainComplicationText.Builder(text).build();
    }

    private static boolean hasIcon(@NonNull ComplicationEntry entry) {
        return entry.icon != null || entry.materialIcon != null || entry.image != null;
    }

    // Without one, or with a name that nothing has, the app's own one-colored icon.
    @NonNull
    private MonochromaticImage createImage(@Nullable String icon, @Nullable String materialIcon, @Nullable String image) {
        if (image != null) {
            int drawable = getDrawable(image);
            if (drawable != 0) {
                return new MonochromaticImage.Builder(Icon.createWithResource(context, drawable)).build();
            }
        }
        Bitmap bitmap = WatchiousIcons.draw(context, icon, materialIcon, ICON_PIXELS);
        return new MonochromaticImage.Builder(bitmap != null ? Icon.createWithBitmap(bitmap) : createAppIcon()).build();
    }

    // The same choice as WearOSSmallIcon.cs of the host.
    @NonNull
    private Icon createAppIcon() {
        int shape = getDrawable("watchious_notification_icon");
        int launcher = context.getApplicationInfo().icon;
        return Icon.createWithResource(context, shape != 0 ? shape : launcher != 0 ? launcher : android.R.drawable.ic_dialog_info);
    }

    private int getDrawable(@NonNull String name) {
        return context.getResources().getIdentifier(name, "drawable", context.getPackageName());
    }

    // PendingIntents that differ only in their extras are the same one to Android, so each route has its own identifier.
    @Nullable
    private PendingIntent createTap(@Nullable String route) {
        Intent launch = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        if (launch == null) {
            return null;
        }
        launch.setIdentifier("watchious_complication_" + id + "_" + route).putExtra(ROUTE_EXTRA, route);
        return PendingIntent.getActivity(context, 0, launch, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
    }
}
