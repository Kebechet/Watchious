package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

private val NAMES = RangeNames("From", "Through", "By")

// SwiftUI's digitalCrownRotation: the crown or the rotating bezel turns Value from From through Through in steps of By.
@Composable
internal fun WatchDigitalCrownRotation(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val value = rememberSteppedValue(node, NAMES, dispatch)
    val isNamed = node.spokenText() != null
    CompositionLocalProvider(LocalIsSilent provides (LocalIsSilent.current || isNamed)) {
        VStackLayout(node.children, 0.dp, dispatch, modifier.stepped(value).containerPadding(node))
    }
}
