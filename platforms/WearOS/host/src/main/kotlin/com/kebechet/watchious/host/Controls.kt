package com.kebechet.watchious.host

import android.content.pm.ApplicationInfo
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.unit.dp
import androidx.wear.compose.foundation.lazy.TransformingLazyColumn
import androidx.wear.compose.foundation.lazy.items
import androidx.wear.compose.foundation.lazy.rememberTransformingLazyColumnState
import androidx.wear.compose.foundation.rotary.RotaryScrollableDefaults
import androidx.wear.compose.material3.CircularProgressIndicator
import androidx.wear.compose.material3.CircularProgressIndicatorDefaults
import androidx.wear.compose.material3.Icon
import androidx.wear.compose.material3.LinearProgressIndicator
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Picker
import androidx.wear.compose.material3.PickerDefaults
import androidx.wear.compose.material3.Text
import androidx.wear.compose.material3.rememberPickerState
import kotlinx.coroutines.delay

@Composable
internal fun WatchList(node: UiNode, dispatch: EventDispatch) {
    val state = rememberTransformingLazyColumnState()
    val crown = rememberScreenCrown()
    // What takes no place would otherwise become an empty row.
    val rows = node.listItems()
    val edges = LocalScreenEdges.current
    val toolbar = edges.toolbar
    val items = listOfNotNull(edges.titleRow, toolbar.topRow) + rows + listOfNotNull(toolbar.bottomRow)
    // When rows come or go, or the title gets another height, the list holds on to the row in its middle. One at its top stays there
    // instead, as on watchOS: a footer that shows while the rows above it load would otherwise push the header off the screen.
    DisposableEffect(edges.title, items.map { it.node.id }) {
        // Not drawn yet, it may be about to return to where the user left it.
        val isDrawn = state.layoutInfo.totalItemsCount > 0
        if (isDrawn && !state.canScrollBackward) {
            state.requestScrollToItem(0, TO_TOP)
        }
        onDispose {}
    }
    val roundArea = rememberRoundArea()
    EdgesScreenScaffold(state, crown, dispatch) { contentPadding: PaddingValues ->
        CompositionLocalProvider(LocalScreenCrown provides crown) {
            // The list's own crown handling, like ScrollView's, so that it can let a Picker have the crown.
            TransformingLazyColumn(
                state = state,
                contentPadding = contentPadding,
                modifier = Modifier
                    .fillMaxSize()
                    .screenCrown(crown, RotaryScrollableDefaults.behavior(state)),
                verticalArrangement = Arrangement.spacedBy(4.dp),
                rotaryScrollableBehavior = null,
            ) {
                items(items, key = { it.node.id }) { item ->
                    val row = item.node
                    val isFirst = row === items.first().node
                    val isLast = row === items.last().node
                    val edgeModifier = if (isFirst || isLast) {
                        val top = row.minimumTopPadding()
                        val bottom = row.minimumBottomPadding()
                        val sides = roundArea?.edgeRowSides(
                            row,
                            top = if (isFirst) maxOf(top, contentPadding.calculateTopPadding()) else null,
                            bottom = if (isLast) maxOf(bottom, contentPadding.calculateBottomPadding()) else null,
                            padding = contentPadding.calculateLeftPadding(LocalLayoutDirection.current),
                        ) ?: Sides.None
                        Modifier.minimumVerticalContentPadding(top, bottom).insideOf(row) { sides }
                    } else {
                        Modifier
                    }
                    if (item.toolbarItems.isNotEmpty()) {
                        ToolbarRow(item.toolbarItems, dispatch, edgeModifier)
                    } else {
                        CompositionLocalProvider(LocalIsEnabled provides (LocalIsEnabled.current && item.isEnabled)) {
                            ListRow(row, isFirst = row === (edges.titleRow ?: rows.first()).node, dispatch, edgeModifier)
                        }
                    }
                }
            }
        }
    }
}

// Far below the middle of the screen, where the list puts an item by itself. It corrects that to the top.
private const val TO_TOP = -1_000_000

private val RING_SIZE = 48.dp
private val SPINNER_SIZE = 32.dp

@Composable
internal fun WatchProgressView(node: UiNode, modifier: Modifier, fillWidth: Modifier) {
    val hasValue = node.progress() != null
    // The indicators call only the first function they get, so it has to read the value itself.
    val progress = { node.progress() ?: 0f }
    val text = node.attribute("Text")
    Column(
        // The indicators themselves say nothing.
        modifier = modifier.semantics(mergeDescendants = true) {
            progressBarRangeInfo = node.progress()?.let { ProgressBarRangeInfo(it, 0f..1f) } ?: ProgressBarRangeInfo.Indeterminate
        },
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterVertically),
    ) {
        if (!text.isNullOrEmpty()) {
            Text(text, Modifier.silentIfSpoken(node), style = MaterialTheme.typography.bodySmall)
        }
        val isLinear = when (val style = node.attribute("Style")) {
            "Linear" -> true
            // Automatic is the platform's own, a ring on Wear OS.
            "Circular", "Automatic", null -> false
            else -> {
                reportUnknownValue(style, "Style", node.type)
                false
            }
        }
        when {
            !hasValue -> CircularProgressIndicator(modifier = Modifier.size(SPINNER_SIZE.withTextSize))
            isLinear -> LinearProgressIndicator(progress, fillWidth)
            else -> {
                val side = listOfNotNull(node.dimension("WidthRequest"), node.dimension("HeightRequest"), RING_SIZE.withTextSize).min()
                CircularProgressIndicator(
                    progress = progress,
                    modifier = Modifier.size(side),
                    strokeWidth = if (side < RING_SIZE) side / 6 else CircularProgressIndicatorDefaults.largeStrokeWidth,
                )
            }
        }
    }
}

private val WHEEL_WIDTH = 120.dp
private val WHEEL_HEIGHT = 100.dp

// Of the screen's height, so that all of it can be seen at once.
private const val LARGEST_WHEEL = 0.6f

private fun UiNode.progress(): Float? = attribute("Value")?.toFloatOrNull()

@Composable
internal fun WatchPicker(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val items = node.attribute("Items")?.takeIf { it.isNotEmpty() }?.split('\n').orEmpty()
    if (items.isEmpty()) {
        return
    }

    val selectedIndex = (node.attribute("SelectedIndex")?.toIntOrNull() ?: 0).coerceIn(0, items.size - 1)
    val state = rememberPickerState(
        initialNumberOfOptions = items.size,
        initiallySelectedIndex = selectedIndex,
        shouldRepeatOptions = false,
    )
    LaunchedEffect(items.size) { state.numberOfOptions = items.size }
    LaunchedEffect(selectedIndex) {
        if (!state.isScrollInProgress && state.selectedOptionIndex != selectedIndex) {
            state.scrollToOption(selectedIndex)
        }
    }
    // Reported once the wheel settles: while it turns, the selected option passes every option on the way, and
    // C# answering each of them would move the wheel under the user's finger. Only after a turn: the clamped first
    // value, or the one the wheel takes when Items shrink, isn't the user's choice, and SwiftUI reports neither.
    LaunchedEffect(state) {
        var hasTurned = false
        snapshotFlow { state.isScrollInProgress to state.selectedOptionIndex }
            .collect { (isScrolling, index) ->
                if (isScrolling) {
                    hasTurned = true
                } else if (hasTurned) {
                    hasTurned = false
                    if (index != node.attribute("SelectedIndex")?.toIntOrNull()) {
                        node.dispatch("selected", index.toString(), dispatch)
                    }
                }
            }
    }

    val text = node.attribute("Text")
    val name = (node.spokenText() ?: text)?.takeIf { it.isNotEmpty() }
    val wheelHeight = minOf(WHEEL_HEIGHT.withTextSize, LocalConfiguration.current.screenHeightDp.dp * LARGEST_WHEEL)
    val isEnabled = LocalIsEnabled.current
    Column(
        modifier = if (isEnabled) modifier else modifier.alpha(DISABLED_ALPHA),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        if (!text.isNullOrEmpty()) {
            // The wheel says it.
            Text(text, Modifier.clearAndSetSemantics {}, style = MaterialTheme.typography.bodySmall)
        }
        // The crown turns the wheel once it is touched (pickerCrown); Picker's own crown handling waits for a focus that a
        // screen with a scrolling list never gives it.
        Picker(
            state = state,
            contentDescription = { listOfNotNull(name, items.getOrNull(state.selectedOptionIndex)).joinToString(", ") },
            modifier = Modifier
                .then(if (node.dimension("WidthRequest") == null) Modifier.width(WHEEL_WIDTH.withTextSize) else Modifier.fillMaxWidth())
                .then(if (node.dimension("HeightRequest") == null) Modifier.height(wheelHeight) else Modifier.weight(1f))
                .then(if (isEnabled) Modifier.pickerCrown(PickerDefaults.rotarySnapBehavior(state)) else Modifier)
                .fadeOutAtTopAndBottom(),
            // It would draw the theme's background over the options at the top and bottom, whatever is behind the picker.
            gradientRatio = 0f,
            userScrollEnabled = isEnabled,
            rotaryScrollableBehavior = null,
        ) { optionIndex ->
            Text(items[optionIndex], style = MaterialTheme.typography.titleMedium)
        }
    }
}

private fun Modifier.fadeOutAtTopAndBottom(): Modifier = this
    .graphicsLayer(compositingStrategy = CompositingStrategy.Offscreen)
    .drawWithContent {
        drawContent()
        drawRect(
            Brush.verticalGradient(
                0f to Color.Transparent,
                PickerDefaults.GradientRatio to Color.Black,
                1f - PickerDefaults.GradientRatio to Color.Black,
                1f to Color.Transparent,
            ),
            blendMode = BlendMode.DstIn,
        )
    }

@Composable
internal fun WatchTextField(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val text = node.attribute("Text").orEmpty()
    val placeholder = node.attribute("Placeholder").orEmpty()
    var value by remember { mutableStateOf(TextFieldValue(text, TextRange(text.length))) }
    // While the user types, C#'s answers to earlier edits arrive after newer edits, and would set the text back. So the field keeps
    // its own text until the user has rested for a moment, then shows C#'s, which is another one when the page changed or refused it.
    var editCount by remember { mutableIntStateOf(0) }
    var isTyping by remember { mutableStateOf(false) }
    LaunchedEffect(editCount) {
        delay(500)
        isTyping = false
    }
    LaunchedEffect(text, isTyping) {
        if (!isTyping && text != value.text) {
            value = TextFieldValue(text, TextRange(text.length))
        }
    }

    val isEnabled = LocalIsEnabled.current
    val background = node.background()
    val colors = MaterialTheme.colorScheme
    val textColor = node.textColor() ?: colors.onSurface
    val textStyle = MaterialTheme.typography.bodyMedium
    BasicTextField(
        value = value,
        onValueChange = { newValue ->
            val isChanged = newValue.text != value.text
            value = newValue
            if (isChanged) {
                isTyping = true
                editCount++
                node.dispatch("changed", newValue.text, dispatch)
            }
        },
        modifier = (if (isEnabled) modifier else modifier.alpha(DISABLED_ALPHA))
            .background(background ?: SolidColor(colors.surfaceContainer), RoundedCornerShape(percent = 50))
            .padding(horizontal = 16.dp, vertical = if (node.dimension("HeightRequest") == null) 12.dp else 0.dp)
            .wrapContentHeight(),
        enabled = isEnabled,
        textStyle = textStyle.copy(color = textColor),
        cursorBrush = SolidColor(if (background == null) colors.primary else textColor),
        singleLine = true,
        decorationBox = { innerTextField ->
            // TalkBack would read a name on the field itself instead of the text in it.
            val name = node.spokenText(ownText = placeholder) ?: placeholder
            Box(if (name.isEmpty()) Modifier else Modifier.semantics { contentDescription = name }) {
                if (value.text.isEmpty()) {
                    val placeholderColor = if (background == null) colors.onSurfaceVariant else textColor.copy(alpha = PLACEHOLDER_ALPHA)
                    Text(placeholder, Modifier.clearAndSetSemantics {}, style = textStyle, color = placeholderColor)
                }
                innerTextField()
            }
        },
    )
}

// How much the placeholder stands back behind a text, on a Background the theme has no color for.
private const val PLACEHOLDER_ALPHA = 0.7f

// A system icon, or an app image, which Watchious.Sdk adds to the app as an Android drawable named like the file.
@Composable
internal fun WatchImage(node: UiNode, modifier: Modifier) {
    val materialName = node.attribute("MaterialIcon")
    val iconName = node.attribute("Icon")
    if (!materialName.isNullOrEmpty() || !iconName.isNullOrEmpty()) {
        WatchIcon(node, materialName, iconName, modifier)
        return
    }

    val context = LocalContext.current
    val source = node.attribute("Source").orEmpty()
    val resourceId = remember(source) {
        if (source.isEmpty()) 0 else context.resources.getIdentifier(source, "drawable", context.packageName)
    }
    if (resourceId == 0) {
        return
    }

    Image(
        painter = painterResource(resourceId),
        contentDescription = null,
        modifier = modifier,
        contentScale = ContentScale.Fit,
    )
}

// MaterialIcon names any Material icon and wins over Icon, the shared set, which stands in when the name isn't found
// (such as an icon R8 left out of a release build). An icon neither finds is logged, and shows as a warning in a
// debuggable build.
@Composable
private fun WatchIcon(node: UiNode, materialName: String?, iconName: String?, modifier: Modifier) {
    val icon = remember(materialName, iconName) {
        val own = if (materialName.isNullOrEmpty()) null else materialIcon(materialName)
        own ?: iconName?.let { name ->
            watchiousIcon(name) ?: run {
                reportUnknownValue(name, "Icon", node.type)
                null
            }
        }
    }
    if (icon == null) {
        val isDebuggable = (LocalContext.current.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE) != 0
        if (isDebuggable) {
            Text(
                "⚠️ ${materialName ?: iconName}",
                modifier = modifier,
                color = MaterialTheme.colorScheme.error,
                style = MaterialTheme.typography.bodySmall,
            )
        }
        return
    }

    // An icon is square, so one side sets both, as SwiftUI's scaledToFit does: Compose scales a vector up only when both
    // sides are fixed.
    val side = node.dimension("WidthRequest") ?: node.dimension("HeightRequest")
    val square = if (side != null) Modifier.size(side) else Modifier
    Icon(imageVector = icon, contentDescription = null, modifier = modifier.then(square))
}

internal fun UiNode.isBlankText(): Boolean = type == UiNode.TEXT_TYPE && text.isNullOrBlank()
