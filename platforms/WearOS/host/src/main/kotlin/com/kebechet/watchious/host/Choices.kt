package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.RowScope
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.wear.compose.material3.CheckboxButton
import androidx.wear.compose.material3.CheckboxButtonDefaults
import androidx.wear.compose.material3.MaterialTheme
import androidx.wear.compose.material3.RadioButton
import androidx.wear.compose.material3.RadioButtonDefaults
import androidx.wear.compose.material3.SplitCheckboxButton
import androidx.wear.compose.material3.SplitRadioButton

// Of the part with the box over the row's Background, as Material's own.
private const val SPLIT_OPACITY = 0.15f

// A CheckBox (CheckBox.cs) and a RadioButton (RadioButton.cs). With an OnClick they have two parts, of which only the one with the box or the
// circle checks the row.

@Composable
internal fun WatchCheckBox(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val isChecked = node.attribute("IsChecked") == "true"
    val check = { isNowChecked: Boolean -> node.dispatch("toggled", isNowChecked.toString(), dispatch) }
    val hasBackground = node.background() != null
    val textColor = node.textColor() ?: MaterialTheme.colorScheme.onSurface
    if (!node.hasTwoParts()) {
        val shape = CheckboxButtonDefaults.checkboxButtonShape
        CheckboxButton(
            checked = isChecked,
            onCheckedChange = check,
            modifier = modifier.choiceBackground(node, shape),
            enabled = LocalIsEnabled.current,
            shape = shape,
            colors = if (hasBackground) {
                CheckboxButtonDefaults.checkboxButtonColors(
                    checkedContainerColor = Color.Transparent,
                    checkedContentColor = textColor,
                    checkedBoxColor = textColor,
                    checkedCheckmarkColor = textColor.opposite(),
                    uncheckedContainerColor = Color.Transparent,
                    uncheckedContentColor = textColor,
                    uncheckedBoxColor = textColor,
                    disabledCheckedContainerColor = Color.Transparent,
                    disabledUncheckedContainerColor = Color.Transparent,
                )
            } else {
                CheckboxButtonDefaults.checkboxButtonColors()
            },
            label = { ChoiceText(node) },
        )
    } else {
        val shape = CheckboxButtonDefaults.splitCheckboxButtonShape
        SplitCheckboxButton(
            checked = isChecked,
            onCheckedChange = check,
            toggleContentDescription = node.choiceName(),
            onContainerClick = { node.dispatch("click", null, dispatch) },
            modifier = modifier.choiceBackground(node, shape),
            enabled = LocalIsEnabled.current,
            shape = shape,
            colors = if (hasBackground) {
                CheckboxButtonDefaults.splitCheckboxButtonColors(
                    checkedContainerColor = Color.Transparent,
                    checkedContentColor = textColor,
                    checkedSplitContainerColor = textColor.copy(alpha = SPLIT_OPACITY),
                    checkedBoxColor = textColor,
                    checkedCheckmarkColor = textColor.opposite(),
                    uncheckedContainerColor = Color.Transparent,
                    uncheckedContentColor = textColor,
                    uncheckedSplitContainerColor = textColor.copy(alpha = SPLIT_OPACITY),
                    uncheckedBoxColor = textColor,
                    disabledCheckedContainerColor = Color.Transparent,
                    disabledUncheckedContainerColor = Color.Transparent,
                )
            } else {
                CheckboxButtonDefaults.splitCheckboxButtonColors()
            },
            label = { ChoiceText(node) },
        )
    }
}

@Composable
internal fun WatchRadioButton(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val isChosen = node.attribute("IsChecked") == "true"
    val choose = { node.dispatch("toggled", "true", dispatch) }
    val hasBackground = node.background() != null
    val textColor = node.textColor() ?: MaterialTheme.colorScheme.onSurface
    if (!node.hasTwoParts()) {
        val shape = RadioButtonDefaults.radioButtonShape
        RadioButton(
            selected = isChosen,
            onSelect = choose,
            modifier = modifier.choiceBackground(node, shape),
            enabled = LocalIsEnabled.current,
            shape = shape,
            colors = if (hasBackground) {
                RadioButtonDefaults.radioButtonColors(
                    selectedContainerColor = Color.Transparent,
                    selectedContentColor = textColor,
                    selectedControlColor = textColor,
                    unselectedContainerColor = Color.Transparent,
                    unselectedContentColor = textColor,
                    unselectedControlColor = textColor,
                    disabledSelectedContainerColor = Color.Transparent,
                    disabledUnselectedContainerColor = Color.Transparent,
                )
            } else {
                RadioButtonDefaults.radioButtonColors()
            },
            label = { ChoiceText(node) },
        )
    } else {
        val shape = RadioButtonDefaults.splitRadioButtonShape
        SplitRadioButton(
            selected = isChosen,
            onSelectionClick = choose,
            selectionContentDescription = node.choiceName(),
            onContainerClick = { node.dispatch("click", null, dispatch) },
            modifier = modifier.choiceBackground(node, shape),
            enabled = LocalIsEnabled.current,
            shape = shape,
            colors = if (hasBackground) {
                RadioButtonDefaults.splitRadioButtonColors(
                    selectedContainerColor = Color.Transparent,
                    selectedContentColor = textColor,
                    selectedSplitContainerColor = textColor.copy(alpha = SPLIT_OPACITY),
                    selectedControlColor = textColor,
                    unselectedContainerColor = Color.Transparent,
                    unselectedContentColor = textColor,
                    unselectedSplitContainerColor = textColor.copy(alpha = SPLIT_OPACITY),
                    unselectedControlColor = textColor,
                    disabledSelectedContainerColor = Color.Transparent,
                    disabledUnselectedContainerColor = Color.Transparent,
                )
            } else {
                RadioButtonDefaults.splitRadioButtonColors()
            },
            label = { ChoiceText(node) },
        )
    }
}

private fun Color.opposite(): Color = if (luminance() > 0.5f) Color.Black else Color.White

// The control's own colors are clear where it has a Background.
@Composable
private fun Modifier.choiceBackground(node: UiNode, shape: Shape): Modifier {
    val background = node.background()
    return (if (background != null) background(background, shape) else this).ambientOutline(shape)
}

// TalkBack reads both of them, so each has the name.
internal fun UiNode.hasTwoParts(): Boolean = (type == "CheckBox" || type == "RadioButton") && events["click"] != null

private fun UiNode.choiceName(): String? = attribute("Description") ?: attribute("Text")

@Composable
private fun RowScope.ChoiceText(node: UiNode) {
    val text = node.attribute("Text")
    if (text.isNullOrEmpty()) {
        return
    }

    val spokenText = if (node.hasTwoParts()) node.spokenText() else null
    val modifier = if (spokenText == null) Modifier.silentIfSpoken(node) else Modifier.clearAndSetSemantics { contentDescription = spokenText }
    WatchText(text, modifier, textAlign = startOfLayout)
}
