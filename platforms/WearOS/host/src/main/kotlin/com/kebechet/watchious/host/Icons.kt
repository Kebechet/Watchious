package com.kebechet.watchious.host

import android.content.pm.ApplicationInfo
import android.util.Log
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.Chat
import androidx.compose.material.icons.automirrored.rounded.DirectionsBike
import androidx.compose.material.icons.automirrored.rounded.DirectionsRun
import androidx.compose.material.icons.automirrored.rounded.DirectionsWalk
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.automirrored.rounded.List
import androidx.compose.material.icons.automirrored.rounded.VolumeUp
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Alarm
import androidx.compose.material.icons.rounded.BatteryFull
import androidx.compose.material.icons.rounded.Bedtime
import androidx.compose.material.icons.rounded.Bolt
import androidx.compose.material.icons.rounded.CalendarToday
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.ChevronLeft
import androidx.compose.material.icons.rounded.ChevronRight
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.Delete
import androidx.compose.material.icons.rounded.Edit
import androidx.compose.material.icons.rounded.Favorite
import androidx.compose.material.icons.rounded.FitnessCenter
import androidx.compose.material.icons.rounded.Home
import androidx.compose.material.icons.rounded.Info
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.KeyboardArrowUp
import androidx.compose.material.icons.rounded.LocalFireDepartment
import androidx.compose.material.icons.rounded.LocationOn
import androidx.compose.material.icons.rounded.Lock
import androidx.compose.material.icons.rounded.Mic
import androidx.compose.material.icons.rounded.MusicNote
import androidx.compose.material.icons.rounded.Notifications
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.Person
import androidx.compose.material.icons.rounded.Phone
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Pool
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Remove
import androidx.compose.material.icons.rounded.Schedule
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Settings
import androidx.compose.material.icons.rounded.Share
import androidx.compose.material.icons.rounded.Star
import androidx.compose.material.icons.rounded.Stop
import androidx.compose.material.icons.rounded.Timer
import androidx.compose.material.icons.rounded.Warning
import androidx.compose.material.icons.rounded.WaterDrop
import androidx.compose.material.icons.rounded.WbSunny
import androidx.compose.material.icons.rounded.Wifi
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.Dp
import androidx.wear.compose.material3.Icon
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.MaterialTheme

// Watchious's shared icons (Watchious.Controls.Icon) as Material icons of the Rounded style, the style of Wear OS.
// Referenced one by one, so that R8 keeps these and drops the rest of material-icons-extended from a release app.
internal fun watchiousIcon(name: String): ImageVector? = when (name) {
    "Heart" -> Icons.Rounded.Favorite
    "Star" -> Icons.Rounded.Star
    "Bell" -> Icons.Rounded.Notifications
    "Home" -> Icons.Rounded.Home
    "Person" -> Icons.Rounded.Person
    "Settings" -> Icons.Rounded.Settings
    "Info" -> Icons.Rounded.Info
    "Warning" -> Icons.Rounded.Warning
    "Search" -> Icons.Rounded.Search
    "Lock" -> Icons.Rounded.Lock
    "Plus" -> Icons.Rounded.Add
    "Minus" -> Icons.Rounded.Remove
    "Checkmark" -> Icons.Rounded.Check
    "Close" -> Icons.Rounded.Close
    "Edit" -> Icons.Rounded.Edit
    "Delete" -> Icons.Rounded.Delete
    "Refresh" -> Icons.Rounded.Refresh
    "Share" -> Icons.Rounded.Share
    "ChevronLeft" -> Icons.Rounded.ChevronLeft
    "ChevronRight" -> Icons.Rounded.ChevronRight
    "ChevronUp" -> Icons.Rounded.KeyboardArrowUp
    "ChevronDown" -> Icons.Rounded.KeyboardArrowDown
    "ChevronBackward" -> Icons.AutoMirrored.Rounded.KeyboardArrowLeft
    "ChevronForward" -> Icons.AutoMirrored.Rounded.KeyboardArrowRight
    "Play" -> Icons.Rounded.PlayArrow
    "Pause" -> Icons.Rounded.Pause
    "Stop" -> Icons.Rounded.Stop
    "Microphone" -> Icons.Rounded.Mic
    "Speaker" -> Icons.AutoMirrored.Rounded.VolumeUp
    "Music" -> Icons.Rounded.MusicNote
    "Phone" -> Icons.Rounded.Phone
    "Message" -> Icons.AutoMirrored.Rounded.Chat
    "Location" -> Icons.Rounded.LocationOn
    "Calendar" -> Icons.Rounded.CalendarToday
    "Clock" -> Icons.Rounded.Schedule
    "Timer" -> Icons.Rounded.Timer
    "Alarm" -> Icons.Rounded.Alarm
    "Run" -> Icons.AutoMirrored.Rounded.DirectionsRun
    "Walk" -> Icons.AutoMirrored.Rounded.DirectionsWalk
    "Bike" -> Icons.AutoMirrored.Rounded.DirectionsBike
    "Swim" -> Icons.Rounded.Pool
    "Dumbbell" -> Icons.Rounded.FitnessCenter
    "Flame" -> Icons.Rounded.LocalFireDepartment
    "Bolt" -> Icons.Rounded.Bolt
    "Drop" -> Icons.Rounded.WaterDrop
    "Moon" -> Icons.Rounded.Bedtime
    "Sun" -> Icons.Rounded.WbSunny
    "Battery" -> Icons.Rounded.BatteryFull
    "Wifi" -> Icons.Rounded.Wifi
    "List" -> Icons.AutoMirrored.Rounded.List
    else -> null
}

// Any other Material icon of the Rounded style, by its Compose name: each is a getter on Icons.Rounded (or on
// Icons.AutoMirrored.Rounded for the ones that turn around in right-to-left languages), compiled into a class of its
// own. ⚠️ R8 drops the ones no code references, so Watchious.Sdk.targets writes keep rules for the ones that the app's
// pages name and the ones it lists as WatchiousMaterialIcon items.
internal fun materialIcon(name: String): ImageVector? {
    val candidates = listOf(
        Triple("androidx.compose.material.icons.automirrored.rounded", Icons.AutoMirrored.Rounded, Icons.AutoMirrored.Rounded::class.java),
        Triple("androidx.compose.material.icons.rounded", Icons.Rounded, Icons.Rounded::class.java),
    )
    for ((packageName, receiver, receiverClass) in candidates) {
        val icon = runCatching {
            Class.forName("$packageName.${name}Kt").getMethod("get$name", receiverClass).invoke(null, receiver) as ImageVector
        }.getOrNull()
        if (icon != null) {
            return icon
        }
    }

    Log.w(LOG_TAG, "Unknown Material icon $name: no Icons.Rounded.$name or Icons.AutoMirrored.Rounded.$name")
    return null
}

internal fun UiNode.hasIcon(): Boolean = !attribute("MaterialIcon").isNullOrEmpty() || !attribute("Icon").isNullOrEmpty()

// MaterialIcon names any Material icon and wins over Icon, the shared set, which stands in when the name isn't found (such as an icon
// R8 left out of a release build).
@Composable
internal fun UiNode.icon(): ImageVector? {
    val materialName = attribute("MaterialIcon")
    val iconName = attribute("Icon")
    return remember(materialName, iconName) {
        val own = if (materialName.isNullOrEmpty()) null else materialIcon(materialName)
        own ?: iconName?.let { name ->
            watchiousIcon(name) ?: run {
                reportUnknownValue(name, "Icon", type)
                null
            }
        }
    }
}

// The icon that a control names. One that isn't found is logged, and shows as a warning in a debuggable build.
@Composable
internal fun WatchIcon(node: UiNode, side: Dp?, modifier: Modifier = Modifier, contentDescription: String? = null, tint: Color? = null) {
    val icon = node.icon()
    if (icon == null) {
        val isDebuggable = (LocalContext.current.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE) != 0
        if (isDebuggable) {
            WatchText(
                "⚠️ ${node.attribute("MaterialIcon") ?: node.attribute("Icon")}",
                modifier = modifier,
                color = MaterialTheme.colorScheme.error,
                style = MaterialTheme.typography.bodySmall,
            )
        }
        return
    }

    val color = tint ?: LocalContentColor.current
    // Compose scales a vector up only when both sides are fixed.
    Icon(
        imageVector = icon,
        contentDescription = contentDescription,
        modifier = (if (side != null) modifier.size(side) else modifier).placeholderBlock(PICTURE_BLOCK, color),
        tint = color,
    )
}

// What TalkBack says for an icon that nothing else names: "Chevron left" for ChevronLeft.
internal fun UiNode.iconName(): String? {
    val name = attribute("Icon")?.takeIf { it.isNotEmpty() } ?: attribute("MaterialIcon")?.takeIf { it.isNotEmpty() } ?: return null
    return name.replace(WORD_START) { " " + it.value.lowercase() }
}

private val WORD_START = Regex("(?<=[a-z0-9])[A-Z]")
