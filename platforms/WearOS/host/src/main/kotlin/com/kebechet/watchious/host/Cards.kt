package com.kebechet.watchious.host

import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.painter.BrushPainter
import androidx.compose.ui.graphics.painter.ColorPainter
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.Card
import androidx.wear.compose.material3.CardColors
import androidx.wear.compose.material3.CardDefaults
import androidx.wear.compose.material3.LocalContentColor
import androidx.wear.compose.material3.Text

private val ICON_SPACING = 6.dp

// Material's TitleCard (Card.cs), also with only a line around it or a picture behind it.
@Composable
internal fun WatchCard(node: UiNode, dispatch: EventDispatch, modifier: Modifier) {
    val isAmbient = LocalIsAmbient.current
    val picture = node.attribute("BackgroundImageSource")?.let { rememberCardPicture(it) }
    val brush = if (picture == null) node.background() else null
    val isOutlined = node.isOutlinedCard() || isAmbient
    val colors = when {
        isAmbient -> CardDefaults.outlinedCardColors()
        picture != null -> CardDefaults.cardWithContainerPainterColors()
        brush != null -> brushColors(node.textColor() ?: Color.Unspecified)
        isOutlined -> CardDefaults.outlinedCardColors()
        else -> CardDefaults.cardColors()
    }
    // Also for one that isn't shown on the dimmed screen: a card without a painter is another one, whose content would start anew.
    val painter = when {
        isAmbient && (picture != null || node.attribute("Background") != null) -> remember { ColorPainter(Color.Transparent) }
        // Without its own size Material would stretch it.
        picture != null -> CardDefaults.containerPainter(picture, sizeToIntrinsics = true, contentScale = ContentScale.Crop)
        brush != null -> remember(brush) { BrushPainter(brush) }
        else -> null
    }
    val border = if (isOutlined) CardDefaults.outlinedCardBorder() else null
    val padding = if (picture == null) CardDefaults.ContentPadding else CardDefaults.CardWithContainerPainterContentPadding
    val content: @Composable ColumnScope.() -> Unit = { CardContent(node, colors, dispatch) }
    if ("click" !in node.events) {
        // TalkBack reads its texts as one.
        val textModifier = modifier.semantics(mergeDescendants = true) {}
        if (painter == null) {
            Card(textModifier, colors = colors, border = border, contentPadding = padding, content = content)
        } else {
            Card(painter, textModifier, colors = colors, border = border, contentPadding = padding, content = content)
        }
        return
    }

    val isEnabled = LocalIsEnabled.current
    val onClick = { node.dispatch("click", null, dispatch) }
    // Material's card looks the same when it is disabled.
    val buttonModifier = modifier.semantics { role = Role.Button }.then(if (isEnabled) Modifier else Modifier.alpha(DISABLED_ALPHA))
    if (painter == null) {
        Card(onClick, buttonModifier, enabled = isEnabled, colors = colors, border = border, contentPadding = padding, content = content)
    } else {
        Card(onClick, painter, buttonModifier, enabled = isEnabled, colors = colors, border = border, contentPadding = padding, content = content)
    }
}

@Composable
private fun CardContent(node: UiNode, colors: CardColors, dispatch: EventDispatch) {
    val title = node.attribute("Title")
    val time = node.attribute("Time")
    val subtitle = node.attribute("Subtitle")
    val hasContent = node.children.any { !it.takesNoPlace() }
    val content: @Composable () -> Unit = { CardChildren(node, dispatch) }
    if (title == null && time == null && subtitle == null && !node.hasIcon()) {
        CompositionLocalProvider(LocalContentColor provides colors.contentColor, content = content)
        return
    }

    val textModifier = Modifier.silentIfSpoken(node)
    CardDefaults.TitleCardContent(
        title = {
            if (node.hasIcon()) {
                WatchIcon(node, CardDefaults.AppImageSize, Modifier.align(Alignment.CenterVertically))
                Spacer(Modifier.width(ICON_SPACING))
            }
            if (title != null) {
                Text(title, textModifier)
            }
        },
        time = if (time == null) null else ({ Text(time, textModifier, maxLines = 1) }),
        subtitle = if (subtitle == null) null else ({ Text(subtitle, textModifier) }),
        colors = colors,
        content = if (hasContent) content else null,
    )
}

@Composable
private fun CardChildren(node: UiNode, dispatch: EventDispatch) {
    CompositionLocalProvider(
        // The card itself is kept to the round screen.
        LocalRoundArea provides null,
        LocalIsSilent provides (LocalIsSilent.current || node.spokenText() != null),
    ) {
        Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(DEFAULT_SPACING.dp)) {
            ColumnChildren(node.children, dispatch, LayoutParent.CARD)
        }
    }
}

@Composable
private fun rememberCardPicture(source: String): Painter? =
    if (PictureSource.isAddress(source)) rememberPicture(acrossScreen(source)) else appPicture(source)

@Composable
private fun brushColors(textColor: Color): CardColors = CardDefaults.cardWithContainerPainterColors(
    contentColor = textColor,
    appNameColor = textColor,
    timeColor = textColor.secondary(),
    titleColor = textColor,
    subtitleColor = textColor.secondary(),
)

private fun UiNode.isOutlinedCard(): Boolean = when (val style = attribute("Style")) {
    "Outlined" -> true
    "Filled", null -> false
    else -> {
        reportUnknownValue(style, "Style", type)
        false
    }
}
