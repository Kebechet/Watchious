package com.kebechet.watchious.glance

import androidx.wear.protolayout.TypeBuilders.StringLayoutConstraint
import androidx.wear.protolayout.expression.DynamicBuilders.DynamicDuration
import androidx.wear.protolayout.expression.DynamicBuilders.DynamicInstant
import androidx.wear.protolayout.expression.DynamicBuilders.DynamicInt32
import androidx.wear.protolayout.expression.DynamicBuilders.DynamicString
import androidx.wear.protolayout.types.LayoutString
import androidx.wear.protolayout.types.asLayoutConstraint
import androidx.wear.protolayout.types.asLayoutString
import androidx.wear.protolayout.types.layoutString
import java.time.Duration
import java.time.Instant

private const val PLACE = "{0}"
private val ZERO: DynamicString = DynamicString.constant("0:00")
private val TWO_DIGITS = DynamicInt32.IntFormatter.Builder().setMinIntegerDigits(2).build()
private val PLAIN_DIGITS = DynamicInt32.IntFormatter.Builder().setGroupingUsed(false).build()

// A time that counts is an expression that the watch works out every second, without the app. A watch whose Tiles are too old for that
// (Wear OS 3 without updates) shows the time that was right when it asked for the card.
internal fun GlanceText.toLayoutString(now: Instant): LayoutString {
    val duration = duration(now) ?: return text.layoutString
    // The place that the watch keeps free for the text, as it doesn't lay the Tile out again every second.
    val longest = if (end != null && duration < Duration.ofHours(1)) "00:00" else "0:00:00"
    return toDynamicString().asLayoutString(toStaticString(now), text.replace(PLACE, longest).asLayoutConstraint())
}

internal fun GlanceText.toStaticString(now: Instant): String {
    val seconds = duration(now)?.seconds ?: return text
    val minutes = seconds / 60 % 60
    val time = if (seconds >= 3600) "%d:%02d:%02d".format(seconds / 3600, minutes, seconds % 60) else "%d:%02d".format(minutes, seconds % 60)
    return text.replace(PLACE, time)
}

internal fun GlanceText.toDynamicString(): DynamicString {
    if (!isTime) {
        return DynamicString.constant(text)
    }
    val now = DynamicInstant.platformTimeWithSecondsPrecision()
    val duration = end?.let { now.durationUntil(DynamicInstant.withSecondsPrecision(it)) }
        ?: DynamicInstant.withSecondsPrecision(start!!).durationUntil(now)
    return DynamicString.constant(text.substringBefore(PLACE)).concat(duration.format()).concat(DynamicString.constant(text.substringAfter(PLACE)))
}

private fun GlanceText.duration(now: Instant): Duration? {
    val duration = end?.let { Duration.between(now, it) } ?: start?.let { Duration.between(it, now) }
    return duration?.coerceAtLeast(Duration.ZERO)
}

private fun DynamicDuration.format(): DynamicString {
    val seconds = DynamicString.constant(":").concat(secondsPart.format(TWO_DIGITS))
    val withHours = toIntHours().format(PLAIN_DIGITS).concat(DynamicString.constant(":")).concat(minutesPart.format(TWO_DIGITS)).concat(seconds)
    val withoutHours = minutesPart.format(PLAIN_DIGITS).concat(seconds)
    val counting = DynamicString.onCondition(toIntHours().gt(0)).use(withHours).elseUse(withoutHours)
    return DynamicString.onCondition(toIntSeconds().gt(0)).use(counting).elseUse(ZERO)
}
