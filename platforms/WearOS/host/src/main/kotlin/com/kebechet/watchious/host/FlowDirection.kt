package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDirection
import androidx.compose.ui.unit.LayoutDirection
import androidx.wear.compose.material3.Typography

// The FlowDirection (FlowDirection.cs) of the NavigationStack, which has the theme's, or of a page. Without one, what is around it: in the
// end Android's, for the language that the app has resources in and only with supportsRtl in its manifest.
@Composable
internal fun WithFlowDirection(node: UiNode?, content: @Composable () -> Unit) {
    val direction = when (val value = node?.attribute("FlowDirection")) {
        null -> LocalLayoutDirection.current
        "LeftToRight" -> LayoutDirection.Ltr
        "RightToLeft" -> LayoutDirection.Rtl
        else -> {
            reportUnknownValue(value, "FlowDirection", node.type)
            LocalLayoutDirection.current
        }
    }
    CompositionLocalProvider(LocalLayoutDirection provides direction, content = content)
}

// Where the layout starts and ends. TextAlign.Start is where the text itself starts, which is the other side for an English text in an
// Arabic app.
internal val startOfLayout: TextAlign
    @Composable @ReadOnlyComposable
    get() = if (LocalLayoutDirection.current == LayoutDirection.Rtl) TextAlign.Right else TextAlign.Left

internal val endOfLayout: TextAlign
    @Composable @ReadOnlyComposable
    get() = if (LocalLayoutDirection.current == LayoutDirection.Rtl) TextAlign.Left else TextAlign.Right

// Material's own, for texts that run as their first letter does, as in Android's views and SwiftUI. Compose lets all of them run as the
// layout does, which would turn "5.2 km" into "km 5.2" in an Arabic app, and "+1", which has no letter, into "1+".
internal val appTypography: Typography by lazy {
    fun TextStyle.byContent() = copy(textDirection = TextDirection.ContentOrLtr)
    with(Typography()) {
        copy(
            displayLarge = displayLarge.byContent(),
            displayMedium = displayMedium.byContent(),
            displaySmall = displaySmall.byContent(),
            titleLarge = titleLarge.byContent(),
            titleMedium = titleMedium.byContent(),
            titleSmall = titleSmall.byContent(),
            labelLarge = labelLarge.byContent(),
            labelMedium = labelMedium.byContent(),
            labelSmall = labelSmall.byContent(),
            bodyLarge = bodyLarge.byContent(),
            bodyMedium = bodyMedium.byContent(),
            bodySmall = bodySmall.byContent(),
            bodyExtraSmall = bodyExtraSmall.byContent(),
            numeralExtraLarge = numeralExtraLarge.byContent(),
            numeralLarge = numeralLarge.byContent(),
            numeralMedium = numeralMedium.byContent(),
            numeralSmall = numeralSmall.byContent(),
            numeralExtraSmall = numeralExtraSmall.byContent(),
        )
    }
}
