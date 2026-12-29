package com.kebechet.watchious.host

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.animation.core.spring
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.CompositingStrategy
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.Dialog
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.Picker
import androidx.wear.compose.material3.PickerDefaults
import androidx.wear.compose.material3.PickerState
import kotlinx.coroutines.delay

private val WHEEL_WIDTH = 120.dp
private val WHEEL_HEIGHT = 100.dp

// Of the screen's height, so that all of it can be seen at once.
private const val LARGEST_WHEEL = 0.6f

private const val PAGE_ID = -1
private const val LIST_ID = -2

// Which wheel of a PickerGroup the crown turns: the one that was touched last. The others only show their chosen option.
private class PickerGroup(first: Int?) {
    var turned by mutableStateOf(first)
}

private val LocalPickerGroup = compositionLocalOf<PickerGroup?> { null }

// A Picker (Picker.cs): a wheel, or a row that opens the options.
@Composable
internal fun WatchPicker(node: UiNode, dispatch: EventDispatch, modifier: Modifier, fillWidth: Modifier) {
    val items = node.attribute("Items")?.takeIf { it.isNotEmpty() }?.split('\n').orEmpty()
    if (items.isEmpty()) {
        return
    }

    val selectedIndex = (node.attribute("SelectedIndex")?.toIntOrNull() ?: 0).coerceIn(0, items.size - 1)
    if (node.isPickerRow()) {
        PickerRow(node, items, selectedIndex, dispatch, modifier.then(fillWidth))
    } else {
        Wheel(node, items, selectedIndex, dispatch, modifier)
    }
}

internal fun UiNode.isPickerRow(): Boolean {
    if (type in FULL_SCREEN_PICKERS) {
        return true
    }
    if (type != "Picker" || parent?.type == "PickerGroup") {
        return false
    }
    return when (val style = attribute("Style")) {
        "NavigationLink" -> true
        "Wheel" -> false
        "Automatic", null -> isInList()
        else -> {
            reportUnknownValue(style, "Style", type)
            isInList()
        }
    }
}

private fun UiNode.isInList(): Boolean = generateSequence(parent) { it.parent }.any { it.type == "List" }

@Composable
private fun PickerRow(node: UiNode, items: List<String>, selectedIndex: Int, dispatch: EventDispatch, modifier: Modifier) {
    var isOpen by remember { mutableStateOf(false) }
    ChoiceRow(node, items[selectedIndex], modifier) { isOpen = true }
    PickerOptions(node.attribute("Text").orEmpty(), items, selectedIndex, isOpen, onClose = { isOpen = false }) { index ->
        isOpen = false
        if (index != selectedIndex) {
            node.dispatch("selected", index.toString(), dispatch)
        }
    }
}

// Looks like a tonal Button, with what is chosen as its second text.
@Composable
internal fun ChoiceRow(node: UiNode, chosen: String, modifier: Modifier, onOpen: () -> Unit) {
    val text = node.attribute("Text").orEmpty()
    val colors = listOf("Background", "TextColor").mapNotNull { name -> node.attribute(name)?.let { name to it } }
    val button = remember(text, chosen, colors) {
        UiNode(node.id, "Button").also {
            it.attributes += colors
            it.attributes["Style"] = "Tonal"
            it.attributes["Text"] = text.ifEmpty { chosen }
            if (text.isNotEmpty()) {
                it.attributes["SecondaryText"] = chosen
            }
            it.events["click"] = 0
        }
    }
    val name = node.spokenText(ownText = text)
    WatchButton(
        button,
        dispatch = { _, _, _ -> onOpen() },
        modifier = modifier.semantics {
            role = Role.DropdownList
            if (name != null) {
                contentDescription = listOf(name, chosen).filter { it.isNotEmpty() }.joinToString(", ")
            }
        },
    )
}

// The options on a screen of their own: a page as C# would send it, with a List of radio buttons.
@Composable
private fun PickerOptions(title: String, items: List<String>, selectedIndex: Int, isOpen: Boolean, onClose: () -> Unit, onChoose: (Int) -> Unit) {
    val choose by rememberUpdatedState(onChoose)
    Dialog(visible = isOpen, onDismissRequest = onClose, modifier = Modifier.passesExtraButtonsOn()) {
        val page = remember(title, items) { optionsPage(title, items, selectedIndex) }
        SideEffect {
            page.children.single().children.forEachIndexed { index, option -> option.attributes["IsChecked"] = (index == selectedIndex).toString() }
        }
        CompositionLocalProvider(
            LocalScreenCrown provides null,
            LocalTabsCrown provides null,
            LocalPageHeight provides null,
            LocalTakenSwipes provides setOf("Right"),
        ) {
            ScreenContent(page, page.screenEdges()) { index, eventName, _ ->
                // One that fades out has its answer.
                if (isOpen && eventName == "toggled") {
                    choose(index.toInt())
                }
            }
        }
    }
}

private fun optionsPage(title: String, items: List<String>, selectedIndex: Int): UiNode {
    val page = UiNode(PAGE_ID, "Page")
    if (title.isNotEmpty()) {
        page.attributes["Title"] = title
    }
    val list = UiNode(LIST_ID, "List").also { it.parent = page }
    page.children += list
    list.children += items.mapIndexed { index, item ->
        UiNode(index, "RadioButton").also {
            it.parent = list
            it.attributes["Text"] = item
            it.events["toggled"] = index.toLong()
        }
    }
    if (selectedIndex > 0) {
        list.scrollRequests += ScrollRequest(list, SCROLL_TO, "1 false Row $selectedIndex Center")
    }
    return page
}

@Composable
private fun Wheel(node: UiNode, items: List<String>, selectedIndex: Int, dispatch: EventDispatch, modifier: Modifier) {
    // Not rememberPickerState, which makes a new one for each index that C# sends, also for the answer to a turn.
    val state = remember(items.size) { PickerState(items.size, selectedIndex, shouldRepeatOptions = false) }
    val group = LocalPickerGroup.current
    // While the user turns, C#'s answers to earlier turns arrive after newer ones, and would turn the wheel back. So it keeps its own option
    // until the user has rested for a moment, then shows C#'s, which is another one when the page changed or refused it.
    var turnCount by remember { mutableIntStateOf(0) }
    var isTurning by remember { mutableStateOf(false) }
    // What C# has, or was told last.
    var knownIndex by remember { mutableStateOf<Int?>(null) }
    LaunchedEffect(turnCount) {
        delay(500)
        isTurning = false
    }
    LaunchedEffect(state, selectedIndex, isTurning) {
        if (!isTurning) {
            knownIndex = node.attribute("SelectedIndex")?.toIntOrNull()
            if (!state.isScrollInProgress) {
                state.placeAt(selectedIndex)
            }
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
                    if (index != knownIndex) {
                        knownIndex = index
                        isTurning = true
                        turnCount++
                        node.dispatch("selected", index.toString(), dispatch)
                    }
                }
            }
    }

    val text = node.attribute("Text")
    val name = (node.spokenText() ?: text)?.takeIf { it.isNotEmpty() }
    val isEnabled = LocalIsEnabled.current
    val optionStyle = MaterialTheme.typography.titleMedium
    val textColor = node.textColor() ?: Color.Unspecified
    val othersOpacity by animateFloatAsState(if (group == null || group.turned == node.id) 1f else 0f, if (canMove()) spring() else snap())
    Column(
        modifier = if (isEnabled) modifier else modifier.alpha(DISABLED_ALPHA),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        if (!text.isNullOrEmpty()) {
            // The wheel says it.
            WatchText(text, Modifier.clearAndSetSemantics {}, color = textColor, style = MaterialTheme.typography.bodySmall)
        }
        // The crown turns the wheel once it is touched (pickerCrown); Picker's own crown handling waits for a focus that a
        // screen with a scrolling list never gives it.
        Picker(
            state = state,
            contentDescription = { listOfNotNull(name, items.getOrNull(state.selectedOptionIndex)).joinToString(", ") },
            modifier = Modifier
                .then(if (group == null && node.dimension("WidthRequest") == null) Modifier.width(WHEEL_WIDTH.withTextSize) else Modifier.fillMaxWidth())
                .then(if (node.dimension("HeightRequest") == null) Modifier.height(wheelHeight()) else Modifier.weight(1f))
                .then(if (isEnabled) Modifier.pickerCrown(node, PickerDefaults.rotarySnapBehavior(state), dispatch) { group?.turned = node.id } else Modifier)
                .fadeOutAtTopAndBottom(optionStyle.lineHeight) { othersOpacity },
            // It would draw the theme's background over the options at the top and bottom, whatever is behind the picker.
            gradientRatio = 0f,
            userScrollEnabled = isEnabled,
            rotaryScrollableBehavior = null,
        ) { optionIndex ->
            WatchText(items[optionIndex], color = textColor, style = optionStyle)
        }
    }
}

// The wheel makes the room before its first option and after its last one only while they are on the screen, and only in the frame after. So
// a jump from far away that ends near one of them ends at another option, until the room is there. In its place already, it doesn't move.
private suspend fun PickerState.placeAt(option: Int) {
    repeat(3) {
        scrollToOption(option)
        withFrameNanos {}
    }
}

@Composable
private fun wheelHeight(): Dp = minOf(WHEEL_HEIGHT.withTextSize, LocalConfiguration.current.screenHeightDp.dp * LARGEST_WHEEL)

// The options around the chosen one, whose line is optionHeight high, also as a whole.
private fun Modifier.fadeOutAtTopAndBottom(optionHeight: TextUnit, othersOpacity: () -> Float): Modifier = this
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
        val opacity = othersOpacity().coerceIn(0f, 1f)
        if (opacity < 1f) {
            val others = Size(size.width, (size.height - optionHeight.toPx()) / 2)
            for (top in listOf(0f, size.height - others.height)) {
                drawRect(Color.Black.copy(alpha = opacity), Offset(0f, top), others, blendMode = BlendMode.DstIn)
            }
        }
    }

// Wheels that share the width equally, and what is between them (PickerGroup.cs).
@Composable
internal fun WatchPickerGroup(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val children = node.children.filterNot { it.takesNoPlace() }
    val group = remember { PickerGroup(children.firstOrNull { it.type == "Picker" }?.id) }
    CompositionLocalProvider(LocalPickerGroup provides group) {
        // Their texts may take a different number of lines.
        Row(modifier.fillMaxWidth(), verticalAlignment = Alignment.Bottom) {
            children.forEach { child ->
                key(child.id) {
                    if (child.type == "Picker") {
                        Box(Modifier.weight(1f)) { RenderNode(child, dispatch, LayoutParent.ROW) }
                    } else {
                        Box(Modifier.height(wheelHeight()), contentAlignment = Alignment.Center) { RenderNode(child, dispatch, LayoutParent.ROW) }
                    }
                }
            }
        }
    }
}
