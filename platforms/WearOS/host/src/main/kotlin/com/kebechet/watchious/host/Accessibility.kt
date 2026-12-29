package com.kebechet.watchious.host

import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.SemanticsPropertyReceiver
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTag
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

// Whether a control around this one has a name that is said instead of the texts in it. What can be used in there still speaks.
internal val LocalIsSilent = compositionLocalOf { false }

// What TalkBack says for a control and what UI tests find it by (View.cs), in RenderNode's modifier for it.
internal fun Modifier.accessibility(node: UiNode, isSilent: Boolean = false): Modifier {
    val automationId = node.attribute("AutomationId")
    val isHidden = node.attribute("IsAccessibilityHidden") == "true"
    val isHeading = node.attribute("IsHeading") == "true"
    val isContainer = node.type in CONTAINERS
    val hasDescription = node.attribute("Description") != null
    val saysAll = isContainer && (hasDescription || node.hasOnlyTexts()) && node.children.none { it.canBeUsed() }
    val spokenText = when {
        node.type in SPEAKING_THEMSELVES || node.hasTwoParts() -> null
        // TalkBack goes on to its parts, which say their texts themselves. What can be tapped is one element with all that is in it.
        isContainer && !hasDescription && !saysAll && node.events.isEmpty() -> node.attribute("Hint")
        else -> node.spokenText()
    }
    val identity: SemanticsPropertyReceiver.() -> Unit = { automationId?.let { testTag = it } }
    if (node.isPlaceholder() && !isHidden) {
        // Its content is made up. Only a Description can say that something loads.
        return clearAndSetSemantics {
            identity()
            node.attribute("Description")?.let { contentDescription = it }
        }
    }
    if (isHidden || (isSilent && !node.canBeUsed())) {
        return clearAndSetSemantics(identity)
    }
    if (spokenText == null && !isHeading && automationId == null) {
        return this
    }

    val properties: SemanticsPropertyReceiver.() -> Unit = {
        identity()
        spokenText?.let { contentDescription = it }
        if (isHeading) {
            heading()
        }
    }
    return if (spokenText != null && saysAll) clearAndSetSemantics(properties) else semantics(properties = properties)
}

// These put their name on a part of theirs.
private val SPEAKING_THEMSELVES = setOf("Picker", "TextField", "Editor") + FULL_SCREEN_PICKERS

private val STACKS = setOf("VStack", "HStack", "ZStack", "Grid", "GridRow")

private val CONTAINERS = STACKS + setOf("ViewThatFits", "LabeledContent")

// Whether there is something in the control that a finger can do something with.
private fun UiNode.canBeUsed(): Boolean = events.isNotEmpty() || fillsPage() || children.any { it.canBeUsed() }

// Whether textsOfParts are all that TalkBack would say for what is in it. A progress has a value too, and a text that updates itself is only
// known where it is drawn, as is which child a ViewThatFits shows.
private fun UiNode.hasOnlyTexts(): Boolean = type != "ViewThatFits" && spokenParts().all {
    when (it.type) {
        "Label" -> !it.showsDate()
        "Image", "Spacer", UiNode.TEXT_TYPE -> true
        in STACKS, "LabeledContent" -> it.hasOnlyTexts()
        else -> false
    }
}

private fun UiNode.spokenParts(): List<UiNode> =
    children.filterNot { it.takesNoPlace() || it.isPlaceholder() || it.attribute("IsAccessibilityHidden") == "true" }

private fun UiNode.textsOfParts(): List<String?> = spokenParts().map { it.spokenText() ?: it.ownText() }

// What TalkBack says instead of the control's own text, or null for that. Compose has no place for a hint, so it follows the name.
internal fun UiNode.spokenText(ownText: String? = ownText()): String? {
    val description = attribute("Description")
    val hint = attribute("Hint").takeIf { description != null || !showsDate() }
    return if (description == null && hint == null) null else listOfNotNull(description ?: ownText, hint).filter { it.isNotEmpty() }.joinToString(", ")
}

private fun UiNode.showsDate(): Boolean = type == "Label" && (attribute("Date") != null || attribute("TimerStart") != null)

internal fun Modifier.hintOfDate(node: UiNode, text: String): Modifier {
    val hint = node.attribute("Hint")
    return if (hint == null || node.attribute("Description") != null || !node.showsDate()) this else semantics { contentDescription = "$text, $hint" }
}

private fun UiNode.ownText(): String? = when (type) {
    // Without a content, a text that updates itself is only known where it is drawn (hintOfDate).
    "Label" -> joinedText()
    "NavigationLink" -> joined(attribute("Text"), attribute("Value"))
    "LabeledContent" -> joined(attribute("Text"), attribute("Value"), *textsOfParts().toTypedArray())
    "Card" -> joined(attribute("Title"), attribute("Time"), attribute("Subtitle"), *textsOfParts().toTypedArray())
    in STACKS -> joined(*textsOfParts().toTypedArray())
    "Button" -> joined(attribute("Text"), attribute("SecondaryText")).ifEmpty { iconName() }
    "IconButton" -> iconName()
    "ToolbarItem" -> attribute("Text")?.takeIf { it.isNotEmpty() } ?: iconName()
    else -> attribute("Text")
}

private fun joined(vararg texts: String?): String = texts.filterNot { it.isNullOrEmpty() }.joinToString(", ")

// For a control's own text: TalkBack reads it after a spokenText on the control around it, which already says it or replaces it.
internal fun Modifier.silentIfSpoken(node: UiNode): Modifier = if (node.spokenText() == null) this else clearAndSetSemantics {}

// A size that grows like the text in it with the text size in the watch's settings.
internal val Dp.withTextSize: Dp
    @Composable
    @ReadOnlyComposable
    get() = this * with(LocalDensity.current) { 16.sp.toDp() / 16.dp }
