package com.kebechet.watchious.host

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.MaterialTheme
import java.text.BreakIterator
import kotlinx.coroutines.delay

// How much the placeholder stands back behind a text, on a Background the theme has no color for.
private const val PLACEHOLDER_ALPHA = 0.7f

// Half the height of a TextField, so that an Editor has the same corners.
private val EDITOR_SHAPE = RoundedCornerShape(21.dp)

private const val EDITOR_LINES = 3

// A TextField or an Editor.
@Composable
internal fun WatchTextField(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val text = node.attribute("Text").orEmpty()
    val placeholder = node.attribute("Placeholder").orEmpty()
    val isEditor = node.type == "Editor"
    // The cursor, which the field keeps in sight: a line goes on at its end, while a long text shows its start.
    var value by remember { mutableStateOf(TextFieldValue(text, TextRange(if (isEditor) 0 else text.length))) }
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
            value = TextFieldValue(text, TextRange(if (isEditor) value.selection.end.coerceAtMost(text.length) else text.length))
        }
    }
    val change = { newValue: TextFieldValue ->
        val isChanged = newValue.text != value.text
        value = newValue
        if (isChanged) {
            isTyping = true
            editCount++
            node.dispatch("changed", newValue.text, dispatch)
        }
    }
    val maxLength = node.attribute("MaxLength")?.toIntOrNull() ?: Int.MAX_VALUE

    val isEnabled = LocalIsEnabled.current
    val isReadOnly = node.attribute("IsReadOnly") == "true"
    val background = node.background()
    val colors = MaterialTheme.colorScheme
    val textColor = node.textColor() ?: colors.onSurface
    val textStyle = MaterialTheme.typography.bodyMedium.copy(color = textColor, textAlign = startOfLayout)
    val hasOwnHeight = node.dimension("HeightRequest") != null
    val shape = if (isEditor) EDITOR_SHAPE else RoundedCornerShape(percent = 50)
    val field = (if (isEnabled) modifier else modifier.alpha(DISABLED_ALPHA))
        .background(background ?: SolidColor(colors.surfaceContainer), shape)
        .ambientOutline(shape)
    val space = Modifier
        .padding(horizontal = 16.dp, vertical = if (hasOwnHeight && !isEditor) 0.dp else 12.dp)
        .wrapContentHeight(if (isEditor) Alignment.Top else Alignment.CenterVertically)
    val content: @Composable (@Composable () -> Unit) -> Unit = { ownText ->
        // TalkBack would read a name on the field itself instead of the text in it.
        val name = node.spokenText(ownText = placeholder) ?: placeholder
        Box(if (name.isEmpty()) Modifier else Modifier.semantics { contentDescription = name }) {
            if (value.text.isEmpty()) {
                val placeholderColor = if (background == null) colors.onSurfaceVariant else textColor.copy(alpha = PLACEHOLDER_ALPHA)
                WatchText(placeholder, Modifier.clearAndSetSemantics {}, color = placeholderColor, style = textStyle, canBeCut = true)
            }
            ownText()
        }
    }

    val systemInput = LocalSystemInput.current
    var hasSystemInput by remember { mutableStateOf(systemInput != null) }
    if (node.attribute("UseSystemInput") == "true" && systemInput != null && hasSystemInput) {
        val open = {
            hasSystemInput = systemInput.open(placeholder) { newText ->
                val shortened = newText.shortenedTo(maxLength)
                change(TextFieldValue(shortened, TextRange(shortened.length)))
                node.dispatch("completed", null, dispatch)
            }
        }
        Box(field.clickable(enabled = isEnabled && !isReadOnly, onClick = open).then(space)) {
            content {
                // As wide as a BasicTextField, which has room for ten letters.
                WatchText("H".repeat(10), Modifier.alpha(0f).clearAndSetSemantics {}, style = textStyle, maxLines = 1, canBeCut = true)
                WatchText(value.text, style = textStyle, overflow = TextOverflow.Ellipsis, maxLines = 1, canBeCut = true)
            }
        }
        return
    }

    BasicTextField(
        value = value,
        onValueChange = { newValue -> change(newValue.shortenedTo(maxLength, value)) },
        modifier = field.then(space),
        enabled = isEnabled,
        readOnly = isReadOnly,
        textStyle = textStyle,
        cursorBrush = SolidColor(if (background == null) colors.primary else textColor),
        singleLine = !isEditor,
        minLines = if (isEditor && !hasOwnHeight) EDITOR_LINES else 1,
        visualTransformation = if (node.isPassword()) PasswordVisualTransformation() else VisualTransformation.None,
        keyboardOptions = node.keyboardOptions(),
        keyboardActions = KeyboardActions(onDone = {
            node.dispatch("completed", null, dispatch)
            // Which closes the keyboard.
            defaultKeyboardAction(ImeAction.Done)
        }),
        decorationBox = { innerTextField -> content(innerTextField) },
    )
}

private fun UiNode.isPassword(): Boolean = attribute("IsPassword") == "true"

private fun UiNode.keyboardOptions(): KeyboardOptions {
    val keyboard = attribute("Keyboard")
    return KeyboardOptions(
        autoCorrectEnabled = if (keyboard == null) null else false,
        keyboardType = when {
            isPassword() && keyboard == "Numeric" -> KeyboardType.NumberPassword
            isPassword() -> KeyboardType.Password
            keyboard == "Numeric" -> KeyboardType.Decimal
            keyboard == "Telephone" -> KeyboardType.Phone
            keyboard == "Email" -> KeyboardType.Email
            keyboard == "Url" -> KeyboardType.Uri
            // "Default" and "Plain"
            else -> KeyboardType.Text
        },
        imeAction = ImeAction.Done,
    )
}

// A full field takes no more letters, also not in the middle of its text, but a long text that was dictated is cut off.
private fun TextFieldValue.shortenedTo(maxLength: Int, old: TextFieldValue): TextFieldValue = when {
    text.length <= maxLength -> this
    old.text.length >= maxLength && text.length > old.text.length -> old
    else -> text.shortenedTo(maxLength).let { TextFieldValue(it, TextRange(selection.end.coerceAtMost(it.length))) }
}

// Not within an emoji or a letter with its accents.
private fun String.shortenedTo(maxLength: Int): String {
    if (length <= maxLength) {
        return this
    }
    val letters = BreakIterator.getCharacterInstance().also { it.setText(this) }
    return substring(0, if (letters.isBoundary(maxLength)) maxLength else letters.preceding(maxLength))
}
