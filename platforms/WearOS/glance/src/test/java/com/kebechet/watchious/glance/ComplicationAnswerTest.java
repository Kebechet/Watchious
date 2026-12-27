package com.kebechet.watchious.glance;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;
import static org.robolectric.Shadows.shadowOf;

import android.app.Application;
import android.content.ComponentName;
import android.content.Intent;
import android.content.IntentFilter;

import androidx.annotation.NonNull;
import androidx.test.core.app.ApplicationProvider;
import androidx.wear.watchface.complications.data.ComplicationData;
import androidx.wear.watchface.complications.data.ComplicationText;
import androidx.wear.watchface.complications.data.ComplicationType;
import androidx.wear.watchface.complications.data.GoalProgressComplicationData;
import androidx.wear.watchface.complications.data.LongTextComplicationData;
import androidx.wear.watchface.complications.data.MonochromaticImageComplicationData;
import androidx.wear.watchface.complications.data.NoDataComplicationData;
import androidx.wear.watchface.complications.data.RangedValueComplicationData;
import androidx.wear.watchface.complications.data.ShortTextComplicationData;
import androidx.wear.watchface.complications.datasource.ComplicationDataTimeline;
import androidx.wear.watchface.complications.datasource.TimelineEntry;

import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.annotation.Config;

import java.nio.file.Files;
import java.nio.file.Paths;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;

// With tests/glance/complications.json, which ComplicationTests.cs records.
@RunWith(RobolectricTestRunner.class)
@Config(sdk = 36)
public final class ComplicationAnswerTest {
    // The time of the file's first entry. The others follow, one each minute.
    private static final Instant NOW = Instant.parse("2026-11-24T18:00:00Z");

    private final Application app = ApplicationProvider.getApplicationContext();
    private List<ComplicationEntry> entries;

    @Before
    public void setUp() throws Exception {
        entries = ComplicationEntry.readAll(new String(Files.readAllBytes(Paths.get(System.getProperty("watchious.glance"), "complications.json"))));
        ComponentName activity = new ComponentName(app, "MainActivity");
        IntentFilter launcher = new IntentFilter(Intent.ACTION_MAIN);
        launcher.addCategory(Intent.CATEGORY_LAUNCHER);
        shadowOf(app.getPackageManager()).addActivityIfNotPresent(activity);
        shadowOf(app.getPackageManager()).addIntentFilterForActivity(activity, launcher);
    }

    @Test
    public void shortText_hasTheTextTheTitleAndTheIcon() {
        ShortTextComplicationData data = (ShortTextComplicationData) answer(ComplicationType.SHORT_TEXT).create(entries.get(1));

        assertEquals("6.2k", read(data.getText()));
        assertEquals("Steps", read(data.getTitle()));
        assertNotNull(data.getMonochromaticImage());
        assertEquals("6,240 steps", read(data.getContentDescription()));
    }

    @Test
    public void entryWithoutMore_isReadWithTheComplicationsName() {
        ShortTextComplicationData data = (ShortTextComplicationData) answer(ComplicationType.SHORT_TEXT).create(entries.get(0));

        assertNull(data.getTitle());
        assertNull(data.getMonochromaticImage());
        assertEquals("My steps: 6.2k", read(data.getContentDescription()));
    }

    @Test
    public void longText_takesTheLongOneAndElseTheShortOne() {
        ComplicationAnswer answer = answer(ComplicationType.LONG_TEXT);

        assertEquals("6,240 of 10,000 steps", read(((LongTextComplicationData) answer.create(entries.get(1))).getText()));
        assertEquals("6.2k", read(((LongTextComplicationData) answer.create(entries.get(0))).getText()));
    }

    @Test
    public void rangedValue_keepsItsRange() {
        RangedValueComplicationData data = (RangedValueComplicationData) answer(ComplicationType.RANGED_VALUE).create(entries.get(3));

        assertEquals(21, data.getValue(), 0);
        assertEquals(-10, data.getMin(), 0);
        assertEquals(35, data.getMax(), 0);
        assertEquals("21°", read(data.getText()));
        assertEquals("Žilina: Slnečno, večer dážď a silný vietor", read(data.getContentDescription()));
    }

    @Test
    public void goalProgress_hasTheGoal() {
        GoalProgressComplicationData data = (GoalProgressComplicationData) answer(ComplicationType.GOAL_PROGRESS).create(entries.get(1));

        assertEquals(6240, data.getValue(), 0);
        assertEquals(10_000, data.getTargetValue(), 0);
    }

    @Test
    public void icon_isAlwaysThere() {
        ComplicationAnswer answer = answer(ComplicationType.MONOCHROMATIC_IMAGE);

        for (ComplicationEntry entry : entries) {
            assertNotNull(((MonochromaticImageComplicationData) answer.create(entry)).getMonochromaticImage());
        }
    }

    @Test
    public void time_isCountedByTheWatchFace() throws Exception {
        List<ComplicationEntry> times = ComplicationEntry.readAll("{\"entries\":[{\"text\":{\"text\":\"{0}\",\"end\":" + NOW.plusSeconds(155).toEpochMilli()
            + "},\"longText\":{\"text\":\"2^3: {0} left\",\"end\":" + NOW.plusSeconds(155).toEpochMilli() + "}},"
            + "{\"text\":{\"text\":\"{0}\",\"start\":" + NOW.minusSeconds(65).toEpochMilli() + "}}]}");

        ShortTextComplicationData left = (ShortTextComplicationData) answer(ComplicationType.SHORT_TEXT).create(times.get(0));
        LongTextComplicationData longText = (LongTextComplicationData) answer(ComplicationType.LONG_TEXT).create(times.get(0));
        ShortTextComplicationData passed = (ShortTextComplicationData) answer(ComplicationType.SHORT_TEXT).create(times.get(1));

        assertEquals("02:35", read(left.getText()));
        assertEquals("2^3: 02:35 left", read(longText.getText()));
        assertEquals("01:05", read(passed.getText()));
    }

    @Test
    public void timeline_givesEachEntryUntilTheNext() {
        ComplicationDataTimeline timeline = answer(ComplicationType.SHORT_TEXT).createTimeline(entries, NOW.plusSeconds(90));

        assertEquals("Steps", read(((ShortTextComplicationData) timeline.getDefaultComplicationData()).getTitle()));
        List<TimelineEntry> later = new ArrayList<>(timeline.getTimelineEntries());
        assertEquals(2, later.size());
        assertEquals(NOW.plusSeconds(120), later.get(0).getValidity().getStart());
        assertEquals(NOW.plusSeconds(180), later.get(0).getValidity().getEnd());
        assertEquals(NOW.plusSeconds(180), later.get(1).getValidity().getStart());
        assertTrue(later.get(1).getValidity().getEnd().isAfter(NOW.plusSeconds(365L * 24 * 3600)));
    }

    @Test
    public void timeline_isEmptyUntilTheFirstEntryStarts() {
        ComplicationAnswer answer = answer(ComplicationType.SHORT_TEXT);

        assertTrue(answer.createTimeline(new ArrayList<>(), NOW).getDefaultComplicationData() instanceof NoDataComplicationData);
        assertTrue(answer.createTimeline(entries.subList(1, 2), NOW).getDefaultComplicationData() instanceof NoDataComplicationData);
    }

    @Test
    public void beforeTheAppsFirstRun_eachTypeHasAnAnswer() {
        List<ComplicationType> types = List.of(ComplicationType.SHORT_TEXT, ComplicationType.LONG_TEXT, ComplicationType.RANGED_VALUE,
            ComplicationType.GOAL_PROGRESS, ComplicationType.MONOCHROMATIC_IMAGE);

        for (ComplicationType type : types) {
            ComplicationData data = answer(type).createEmpty();
            assertEquals(type, data.getType());
            assertNotNull(data.getTapAction());
        }
    }

    @Test
    public void tap_opensTheRoute() {
        ComplicationAnswer answer = answer(ComplicationType.SHORT_TEXT);

        Intent steps = shadowOf(answer.create(entries.get(1)).getTapAction()).getSavedIntent();
        Intent app = shadowOf(answer.create(entries.get(0)).getTapAction()).getSavedIntent();

        assertEquals("/steps/6240", steps.getStringExtra("watchious_route"));
        assertEquals("MainActivity", steps.getComponent().getClassName());
        assertNull(app.getStringExtra("watchious_route"));
        assertTrue(!steps.filterEquals(app));
    }

    @NonNull
    private ComplicationAnswer answer(@NonNull ComplicationType type) {
        return new ComplicationAnswer(app, "steps", "My steps", type);
    }

    @NonNull
    private String read(@NonNull ComplicationText text) {
        return text.getTextAt(app.getResources(), NOW).toString();
    }
}
