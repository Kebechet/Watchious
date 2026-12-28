package com.kebechet.watchious.host

import android.content.pm.ApplicationInfo
import android.util.Log
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.calculateEndPadding
import androidx.compose.foundation.layout.calculateStartPadding
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.background
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.onGloballyPositioned
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTagsAsResourceId
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.rotary.RotaryScrollableDefaults
import androidx.wear.compose.material3.AppScaffold
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.SwitchButton
import androidx.wear.compose.material3.SwitchButtonColors
import androidx.wear.compose.material3.SwitchButtonDefaults

internal typealias EventDispatch = (eventHandlerId: Long, eventName: String, value: String?) -> Unit

@Composable
internal fun WatchiousScreen(root: UiNode, error: HostError?, onDismissError: () -> Unit, dispatch: EventDispatch) {
    val stack = root.children.firstOrNull { it.type == "NavigationStack" }
    WithLessMotion {
        MaterialTheme(colorScheme = appColorScheme(stack), typography = appTypography) {
            CompositionLocalProvider(LocalAppFontFiles provides appFontFiles(stack)) {
                WithFlowDirection(stack) {
                    // UI Automator finds a control by its AutomationId as its resource id.
                    AppScaffold(Modifier.semantics { testTagsAsResourceId = true }) {
                        RenderNodes(root.children, dispatch)
                    }
                    PerformScrollRequests(root, dispatch)
                    ErrorDialog(error, stack?.attribute("ErrorText"), onDismissError)
                }
            }
        }
    }
}

@Composable
private fun RenderNodes(nodes: List<UiNode>, dispatch: EventDispatch) {
    // The node id keeps a control's Compose state (and animations) with its node when siblings are inserted,
    // removed or moved.
    nodes.filterNot { it.takesNoPlace() }.forEach { node ->
        key(node.id) { FillingNode(node, dispatch, Modifier) }
    }
}

// A control outside a stack: a NavigationStack, or a List, ScrollView or TabView that fills a page, unless a WidthRequest or HeightRequest makes
// it smaller.
@Composable
internal fun FillingNode(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    Box(modifier.fillMaxSize(), contentAlignment = alignment(node.horizontalOptions(), node.verticalOptions())) {
        RenderNode(node, dispatch, LayoutParent.COLUMN)
    }
}

@Composable
internal fun RenderNode(node: UiNode, dispatch: EventDispatch, parent: LayoutParent) {
    if (node.type == "NavigationStack") {
        NavigationStack(node, dispatch)
        return
    }

    val isEnabled = LocalIsEnabled.current && node.attribute("IsEnabled") != "false"
    val isPlaceholder = LocalIsPlaceholder.current || node.isPlaceholder()
    CompositionLocalProvider(LocalIsEnabled provides isEnabled, LocalIsPlaceholder provides isPlaceholder) {
        RenderView(node, dispatch, parent, node.viewModifier(dispatch))
    }
}

@Composable
private fun RenderView(node: UiNode, dispatch: EventDispatch, parent: LayoutParent, modifier: Modifier) {
    val pageHeight = LocalPageHeight.current
    // Like MAUI's default HorizontalOptions.Fill: a control (a VStack too) spans the width of a vertical stack, but
    // takes only the width it needs in an HStack, where filling would push its siblings out. Its own Start, Center or
    // End keeps its width too. With a WidthRequest it spans that.
    val keepsWidth = (parent == LayoutParent.ROW || node.keepsOwnWidth() || node.keepsCompactWidth()) && node.attribute("WidthRequest") == null
    val fillWidth = if (keepsWidth) Modifier else Modifier.fillMaxWidth()
    // For a control that has something at both of its ends, which also takes the width that is left in an HStack.
    val spansRow = !node.keepsOwnWidth() || node.attribute("WidthRequest") != null
    val fillRow = if (spansRow) Modifier.fillMaxWidth() else Modifier
    val isEnabled = LocalIsEnabled.current
    when (node.type) {
        "ScrollView" -> Box(modifier) { WatchScrollView(node, dispatch) }
        "HorizontalScrollView" -> WatchHorizontalScrollView(node, dispatch, modifier.then(fillWidth))
        "VStack" -> {
            val stackWidth = if (parent == LayoutParent.OVERLAY && node.horizontalOptions() != LayoutOption.FILL) Modifier else fillWidth
            val height = if (parent == LayoutParent.PAGE && node.attribute("HeightRequest") == null) pageHeight else null
            VStackLayout(node.children, node.spacing().dp, dispatch, modifier.then(stackWidth).containerPadding(node), pageHeight = height)
        }
        // A GridRow is a row of its own only outside a Grid.
        "HStack", "GridRow" -> HStackLayout(node, node.spacing().dp, dispatch, modifier.containerPadding(node))
        "ZStack" -> {
            val width = if (node.horizontalOptions() == LayoutOption.FILL) fillWidth else Modifier
            val height = if (parent == LayoutParent.PAGE && node.verticalOptions() == LayoutOption.FILL) Modifier.fillMaxHeight() else Modifier
            Box(modifier.then(width).then(height).containerPadding(node)) {
                rememberShownChildren(node.children.filterNot { it.takesNoPlace() || it.type == "Spacer" }).forEach { shown ->
                    val child = shown.node
                    key(child.id) {
                        Box(Modifier.align(alignment(child.horizontalOptions(), child.verticalOptions())).then(shown.modifier())) {
                            RenderNode(child, dispatch, LayoutParent.OVERLAY)
                        }
                    }
                }
            }
        }
        "Grid" -> WatchGrid(node, dispatch, modifier.containerPadding(node))
        "ViewThatFits" -> WatchViewThatFits(node, dispatch, parent, modifier)
        "Spacer" -> {
            val length = node.dimension("MinLength") ?: 0.dp
            Spacer(if (parent == LayoutParent.ROW) Modifier.width(length) else Modifier.height(length))
        }
        "Label" -> WatchLabel(node, parent, modifier)
        "Button" -> WatchButton(node, dispatch, modifier.then(fillWidth))
        "IconButton" -> WatchIconButton(node, dispatch, modifier)
        "NavigationLink" -> WatchNavigationLink(node, dispatch, modifier.then(fillRow), spansRow)
        "Card" -> WatchCard(node, dispatch, modifier)
        "LabeledContent" -> {
            val padding = if (parent == LayoutParent.LIST) Modifier.padding(horizontal = ROW_PADDING, vertical = LABELED_ROW_PADDING) else Modifier
            WatchLabeledContent(node, dispatch, modifier.then(fillRow).then(padding))
        }
        "List" -> Box(modifier) { WatchList(node, dispatch) }
        // It draws its Tabs.
        "TabView" -> Box(modifier) { WatchTabView(node, dispatch) }
        // In a List its rows are the List's (listItems).
        "Section" -> Column(modifier.then(fillWidth), horizontalAlignment = Alignment.CenterHorizontally) {
            ColumnChildren(node.children, dispatch, LayoutParent.LIST, DEFAULT_SPACING.dp)
        }
        // In a List only its rows near the screen exist (VirtualRows). Anywhere else all of them do.
        "Virtualize" -> {
            val count = VirtualRows(node, isEnabled).count
            LaunchedEffect(node, count) { node.dispatch("range", "0 ${count - 1}", dispatch) }
            Column(modifier.then(fillWidth), horizontalAlignment = Alignment.CenterHorizontally) {
                ColumnChildren(node.children, dispatch, LayoutParent.COLUMN, DEFAULT_SPACING.dp)
            }
        }
        // Of an item or a row with several controls.
        "VirtualizeItem", "SwipeView" -> Column(modifier.then(fillWidth), horizontalAlignment = Alignment.CenterHorizontally) {
            ColumnChildren(node.children, dispatch, LayoutParent.COLUMN, DEFAULT_SPACING.dp)
        }
        "SectionHeader" -> SectionHeader(node, isListTitle = false, dispatch)
        "SectionFooter" -> SectionFooter(node, dispatch)
        "Image" -> WatchImage(node, parent, if (pageHeight != null && node.isPicture()) modifier.then(pageHeight.pictureHeight) else modifier)
        "Shape", "GraphicsView" -> {
            val width = if (node.horizontalOptions() == LayoutOption.FILL) fillWidth else Modifier
            val height = if (parent == LayoutParent.PAGE && node.verticalOptions() == LayoutOption.FILL) Modifier.fillMaxHeight() else Modifier
            val sized = modifier.then(width).then(height)
            if (node.type == "Shape") WatchShape(node, sized) else WatchDrawing(node, sized)
        }
        "Chart" -> {
            val height = if (parent == LayoutParent.PAGE && node.verticalOptions() == LayoutOption.FILL) Modifier.fillMaxHeight() else Modifier
            WatchChart(node, modifier.then(fillWidth).then(height))
        }
        "ProgressView" -> WatchProgressView(node, modifier, fillWidth)
        "Gauge" -> WatchGauge(node, modifier)
        "Picker" -> WatchPicker(node, dispatch, modifier, fillWidth)
        "PickerGroup" -> WatchPickerGroup(node, dispatch, modifier)
        "DatePicker", "TimePicker", "DurationPicker" -> FullScreenPicker(node, dispatch, modifier.then(fillWidth))
        "TextField", "Editor" -> WatchTextField(node, dispatch, modifier.then(fillWidth))
        "DigitalCrownRotation" -> WatchDigitalCrownRotation(node, dispatch, modifier.then(fillWidth))
        "Slider" -> WatchSlider(node, dispatch, modifier)
        "Stepper" -> WatchStepper(node, dispatch, modifier, parent)
        "NativeView" -> {
            val isFullScreen = parent == LayoutParent.SCREEN
            val size = when {
                isFullScreen -> Modifier.fillMaxSize()
                pageHeight != null && node.isPicture() -> pageHeight.pictureHeight
                else -> Modifier
            }
            NativeView(node, dispatch, modifier.then(size), isFullScreen)
        }
        "CheckBox" -> WatchCheckBox(node, dispatch, modifier.then(if (node.attribute("Text").isNullOrEmpty()) Modifier.wrapContentWidth() else fillWidth))
        "RadioButton" -> WatchRadioButton(node, dispatch, modifier.then(if (node.attribute("Text").isNullOrEmpty()) Modifier.wrapContentWidth() else fillWidth))
        "Toggle" -> {
            val text = node.attribute("Text")
            val background = node.background()
            val shape = SwitchButtonDefaults.switchButtonShape
            val shownModifier = modifier.then(if (text.isNullOrEmpty()) Modifier.wrapContentWidth() else fillWidth)
            SwitchButton(
                checked = node.attribute("IsOn") == "true",
                onCheckedChange = { isOn -> node.dispatch("toggled", isOn.toString(), dispatch) },
                modifier = (if (background != null) shownModifier.background(background, shape) else shownModifier).ambientOutline(shape),
                enabled = isEnabled,
                shape = shape,
                colors = if (background != null) clearSwitchColors(node.textColor()) else SwitchButtonDefaults.switchButtonColors(),
                label = { if (!text.isNullOrEmpty()) WatchText(text, Modifier.silentIfSpoken(node), textAlign = startOfLayout) },
            )
        }
        // Shown on the screen's edges by the page's ScreenScaffold (ScreenEdges.kt), not in the layout.
        "Wear.TimeText", "Wear.CurvedText", "ToolbarItem" -> {}
        // An Apple Watch's own (the Apple namespace in C#).
        "Apple.NowPlayingView" -> {}
        // The app's own look of a notification, which only an Apple Watch has room for.
        "Notification" -> {}
        // Its NativeView draws it (WatchiousNativeView.parts).
        "NativePart" -> {}
        UiNode.TEXT_TYPE -> WatchText(node.text.orEmpty())
        else -> UnknownNode(node, node.type, dispatch, modifier)
    }
}

// A switch whose Background is drawn behind it.
@Composable
private fun clearSwitchColors(textColor: Color?): SwitchButtonColors = SwitchButtonDefaults.switchButtonColors(
    checkedContainerColor = Color.Transparent,
    checkedContentColor = textColor ?: Color.Unspecified,
    uncheckedContainerColor = Color.Transparent,
    uncheckedContentColor = textColor ?: Color.Unspecified,
    disabledCheckedContainerColor = Color.Transparent,
    disabledUncheckedContainerColor = Color.Transparent,
)

// A control this host has no view for: a misspelled element in the Razor markup, a control that C# has and this host
// doesn't yet, or a NativeView that nothing registered, as in live mode. Its children are still shown; a debug build and live mode's
// host also show a warning in its place.
@Composable
internal fun UnknownNode(node: UiNode, name: String, dispatch: EventDispatch, modifier: Modifier) {
    LaunchedEffect(name) {
        Log.w(LOG_TAG, "Unknown control $name: this host has no view for it")
    }
    val context = LocalContext.current
    val isForDevelopment = (context.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE) != 0 || context.packageName == LIVE_HOST
    Column(modifier = modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        if (isForDevelopment) {
            WatchText("⚠️ $name", color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
        }
        ColumnChildren(node.children, dispatch)
    }
}

// Or a page that needs more height than there is, which pageHeight knows.
@Composable
internal fun WatchScrollView(node: UiNode, dispatch: EventDispatch, pageHeight: PageHeight? = null) {
    val scrollState = rememberScrollState(if (node.startsAtEnd()) Int.MAX_VALUE else 0)
    val scroll = remember(scrollState) { ScrollViewScroll(scrollState) }
    rememberFollowsEnd(node, scrollState, scroll, dispatch)
    val crown = rememberScreenCrown(scrollState, controlIsFirst = pageHeight != null && LocalScreenCrown.current == null)
    // How far down the content ends in what scrolls, without the padding below it.
    var contentBottom by remember { mutableIntStateOf(0) }
    val spaceBelowContent = { scrollState.viewportSize + scrollState.value - contentBottom }
    val roundArea = rememberRoundArea()
    val edges = LocalScreenEdges.current
    val toolbar = edges.toolbar
    // Without a List or ScrollView a page shows no title.
    val titleRow = if (pageHeight == null) edges.titleRow else null
    EdgesScreenScaffold(scrollState, crown, spaceBelowContent, dispatch) { contentPadding: PaddingValues ->
        val firstRow = (titleRow ?: toolbar.topRow)?.node ?: node.edgeRow { it.firstOrNull() }
        val lastRow = toolbar.bottomRow?.node ?: node.edgeRow { it.lastOrNull() }
        val top = maxOf(contentPadding.calculateTopPadding(), firstRow?.minimumTopPadding() ?: 0.dp)
        val bottom = maxOf(contentPadding.calculateBottomPadding(), lastRow?.minimumBottomPadding() ?: 0.dp)
        with(LocalDensity.current) {
            scroll.start = top.toPx()
            scroll.end = bottom.toPx()
        }
        val takenSwipes = LocalTakenSwipes.current + setOf("Up", "Down")
        CompositionLocalProvider(LocalScreenCrown provides crown, LocalRoundArea provides roundArea, LocalTakenSwipes provides takenSwipes) {
            Box(
                modifier = Modifier
                    .fillMaxSize()
                    .screenCrown(crown, RotaryScrollableDefaults.behavior(scrollState))
                    .verticalScroll(scrollState)
                    .onGloballyPositioned { scroll.content = it }
                    .roundArea(roundArea)
                    .padding(bottom = bottom),
            ) {
                val direction = LocalLayoutDirection.current
                Column(
                    modifier = Modifier
                        .fillMaxWidth()
                        .onSizeChanged { contentBottom = it.height }
                        .padding(
                            start = contentPadding.calculateStartPadding(direction),
                            top = top,
                            end = contentPadding.calculateEndPadding(direction),
                        )
                        .onSizeChanged { pageHeight?.hasScrolled(it.height) }
                        .containerPadding(node),
                    horizontalAlignment = Alignment.CenterHorizontally,
                ) {
                    ColumnTitleRow(titleRow, dispatch)
                    ColumnToolbarRow(toolbar.topRow, TOP_ROW_PADDING, dispatch)
                    ColumnChildren(node.children, dispatch)
                    ColumnToolbarRow(toolbar.bottomRow, BOTTOM_ROW_PADDING, dispatch)
                }
            }
        }
    }
}

// A name or value this host doesn't know means it and the C# controls don't match
// (https://github.com/Kebechet/Watchious/issues/3). An unknown value is only logged, and the control uses its default;
// an unknown control is shown as a warning in a debuggable build (UnknownNode).
internal fun reportUnknownValue(value: String?, attribute: String, type: String) {
    Log.w(LOG_TAG, "Unknown $attribute value $value on $type")
}

// Without Spacing a stack uses the platform's default, as SwiftUI does.
internal const val DEFAULT_SPACING = 4f

// The app ID of live mode's host, a Release build.
private const val LIVE_HOST = "com.kebechet.watchious.live"

private fun UiNode.spacing(): Float = attribute("Spacing")?.toFloatOrNull() ?: DEFAULT_SPACING

internal fun UiNode.dispatch(eventName: String, value: String?, dispatch: EventDispatch) {
    val eventHandlerId = events[eventName] ?: return
    dispatch(eventHandlerId, eventName, value)
}
