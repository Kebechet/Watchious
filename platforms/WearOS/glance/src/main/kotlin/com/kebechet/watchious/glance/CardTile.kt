package com.kebechet.watchious.glance

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Paint
import androidx.wear.protolayout.ActionBuilders
import androidx.wear.protolayout.DimensionBuilders.dp
import androidx.wear.protolayout.DimensionBuilders.expand
import androidx.wear.protolayout.LayoutElementBuilders.HORIZONTAL_ALIGN_CENTER
import androidx.wear.protolayout.LayoutElementBuilders.HORIZONTAL_ALIGN_START
import androidx.wear.protolayout.LayoutElementBuilders.Layout
import androidx.wear.protolayout.LayoutElementBuilders.LayoutElement
import androidx.wear.protolayout.LayoutElementBuilders.TEXT_ALIGN_CENTER
import androidx.wear.protolayout.LayoutElementBuilders.TEXT_ALIGN_START
import androidx.wear.protolayout.LayoutElementBuilders.VERTICAL_ALIGN_CENTER
import androidx.wear.protolayout.ModifiersBuilders.Clickable
import androidx.wear.protolayout.ProtoLayoutScope
import androidx.wear.protolayout.ResourceBuilders.ImageResource
import androidx.wear.protolayout.TimelineBuilders.TimeInterval
import androidx.wear.protolayout.TimelineBuilders.Timeline
import androidx.wear.protolayout.TimelineBuilders.TimelineEntry
import androidx.wear.protolayout.expression.DynamicBuilders.DynamicString
import androidx.wear.protolayout.layout.androidImageResource
import androidx.wear.protolayout.layout.box
import androidx.wear.protolayout.layout.column
import androidx.wear.protolayout.layout.imageResource
import androidx.wear.protolayout.layout.inlineImageResource
import androidx.wear.protolayout.layout.row
import androidx.wear.protolayout.layout.spacer
import androidx.wear.protolayout.material3.CardColors
import androidx.wear.protolayout.material3.CardDefaults.filledTonalCardColors
import androidx.wear.protolayout.material3.GraphicDataCardDefaults.constructGraphic
import androidx.wear.protolayout.material3.MaterialScope
import androidx.wear.protolayout.material3.Typography
import androidx.wear.protolayout.material3.buttonGroup
import androidx.wear.protolayout.material3.card
import androidx.wear.protolayout.material3.circularProgressIndicator
import androidx.wear.protolayout.material3.graphicDataCard
import androidx.wear.protolayout.material3.icon
import androidx.wear.protolayout.material3.iconButton
import androidx.wear.protolayout.material3.iconEdgeButton
import androidx.wear.protolayout.material3.materialScopeWithResources
import androidx.wear.protolayout.material3.primaryLayout
import androidx.wear.protolayout.material3.text
import androidx.wear.protolayout.material3.textButton
import androidx.wear.protolayout.material3.textEdgeButton
import androidx.wear.protolayout.modifiers.LayoutModifier
import androidx.wear.protolayout.modifiers.background
import androidx.wear.protolayout.modifiers.clickable
import androidx.wear.protolayout.modifiers.clip
import androidx.wear.protolayout.modifiers.contentDescription
import androidx.wear.protolayout.modifiers.padding
import androidx.wear.protolayout.types.LayoutColor
import androidx.wear.protolayout.types.layoutString
import androidx.wear.tiles.RequestBuilders.TileRequest
import java.io.ByteArrayOutputStream
import java.time.Instant

// Read by .NET's WatchiousActivity.
private const val ROUTE_EXTRA = "watchious_route"
private const val ICON_PIXELS = 96
private const val BUTTON_HEIGHT = 48f
private const val GAP = 4f

// A card as a Tile, with the parts and the colors of Material 3: its title, a container with its content that opens the card's page, and
// one button at the edge of the watch or two beside each other.
internal class CardTile(private val context: Context, private val label: String, private val request: TileRequest, private val now: Instant) {
    private val scope: ProtoLayoutScope = request.scope
    private val fontScale = request.deviceConfiguration.fontScale

    // The one that is shown now, and the later ones for the time from their start to the next one's.
    fun createTimeline(cards: List<CardEntry>): Timeline {
        val (later, earlier) = cards.partition { card -> card.start?.isAfter(now) == true }
        val timeline = Timeline.Builder().addTimelineEntry(createEntry(earlier.lastOrNull()).build())
        later.forEachIndexed { index, card ->
            val end = later.getOrNull(index + 1)?.start?.toEpochMilli() ?: Long.MAX_VALUE
            val validity = TimeInterval.Builder().setStartMillis(card.start!!.toEpochMilli()).setEndMillis(end).build()
            timeline.addTimelineEntry(createEntry(card).setValidity(validity).build())
        }
        return timeline.build()
    }

    private fun createEntry(card: CardEntry?): TimelineEntry.Builder {
        val layout = materialScopeWithResources(context, scope, request.deviceConfiguration) { if (card != null) layout(card) else emptyLayout() }
        return TimelineEntry.Builder().setLayout(Layout.fromLayoutElement(layout))
    }

    private fun MaterialScope.layout(card: CardEntry): LayoutElement {
        val single = card.buttons.singleOrNull()
        return primaryLayout(
            titleSlot = { text(card.title.toLayoutString(now), maxLines = 1) },
            mainSlot = { if (card.buttons.size > 1) contentWithButtons(card) else content(card) },
            bottomSlot = if (single != null) ({ edgeButton(single) }) else null,
            onClick = open(card.route, "card"),
        )
    }

    // Before the app has ever run, or with nothing to show. A tap opens the app.
    private fun MaterialScope.emptyLayout(): LayoutElement = primaryLayout(
        titleSlot = { text(label.layoutString, maxLines = 1) },
        mainSlot = { container(open(null, "content"), label, filledTonalCardColors()) { centeredIcon(null, it) } },
        onClick = open(null, "card"),
    )

    private fun MaterialScope.contentWithButtons(card: CardEntry): LayoutElement = column(
        content(card),
        spacer(height = dp(GAP)),
        buttonGroup(height = dp(BUTTON_HEIGHT)) {
            card.buttons.forEachIndexed { index, button -> buttonGroupItem { button(button, "button$index") } }
        },
        width = expand(),
        height = expand(),
    )

    private fun MaterialScope.content(card: CardEntry): LayoutElement {
        val colors = filledTonalCardColors()
        val onClick = open(card.route, "content")
        return when {
            card.value != null -> valueCard(card, onClick, colors)
            card.rows.isNotEmpty() -> container(onClick, card, colors) { rows(card.rows, it) }
            card.body != null -> container(onClick, card, colors) { body(card.body, card.icon, it) }
            else -> container(onClick, card, colors) { centeredIcon(card.icon, it) }
        }
    }

    private fun MaterialScope.valueCard(card: CardEntry, onClick: Clickable, colors: CardColors): LayoutElement {
        val title = card.valueText ?: card.body ?: return container(onClick, card, colors) { ring(card) }
        return graphicDataCard(
            onClick = onClick,
            graphic = { ring(card) },
            title = { text(title.toLayoutString(now), typography = titleTypography(title.toStaticString(now)), maxLines = 2) },
            modifier = description(card),
            content = if (card.valueText != null && card.body != null) ({ text(card.body.toLayoutString(now), maxLines = 2) }) else null,
            height = expand(),
            colors = colors,
            // Above two buttons on a small watch, two lines of a large text need the whole height.
            contentPadding = if (card.buttons.size > 1 && fontScale > 1.1f) padding(top = 2f, bottom = 2f) else padding(top = 8f, bottom = 8f),
        )
    }

    // The card's own size is for a number with three or four digits.
    private fun titleTypography(text: String) = when {
        text.length <= 5 -> Typography.DISPLAY_SMALL
        text.length <= 8 -> Typography.TITLE_LARGE
        else -> Typography.TITLE_SMALL
    }

    // A short one, such as a countdown, has the container for itself.
    private fun bodyTypography(text: String) = when {
        text.length * fontScale <= 8 -> Typography.DISPLAY_SMALL
        text.length * fontScale <= 14 -> Typography.TITLE_MEDIUM
        else -> Typography.BODY_MEDIUM
    }

    private fun MaterialScope.ring(card: CardEntry): LayoutElement {
        val ring = circularProgressIndicator(staticProgress = card.progress)
        val picture = card.icon?.let { createImage(it, colorScheme.primary) } ?: return ring
        return constructGraphic(mainContent = { ring }, iconContent = { icon(picture, tintColor = colorScheme.primary) })
    }

    private fun MaterialScope.body(body: GlanceText, icon: GlanceIcon?, colors: CardColors): LayoutElement {
        val text = box(
            text(
                body.toLayoutString(now),
                typography = bodyTypography(body.toStaticString(now)),
                color = colors.titleColor,
                maxLines = 4,
                alignment = if (icon != null) TEXT_ALIGN_START else TEXT_ALIGN_CENTER,
            ),
            width = expand(),
            height = expand(),
            horizontalAlignment = if (icon != null) HORIZONTAL_ALIGN_START else HORIZONTAL_ALIGN_CENTER,
            verticalAlignment = VERTICAL_ALIGN_CENTER,
        )
        val picture = icon?.let { createImage(it, colors.secondaryIconColor) } ?: return text
        return row(
            icon(picture, width = dp(24f), height = dp(24f), tintColor = colors.secondaryIconColor),
            spacer(width = dp(8f)),
            text,
            width = expand(),
            height = expand(),
            verticalAlignment = VERTICAL_ALIGN_CENTER,
        )
    }

    private fun MaterialScope.rows(rows: List<CardEntry.Row>, colors: CardColors): LayoutElement =
        column(*rows.map { cardRow(it, colors) }.toTypedArray(), width = expand(), height = expand())

    private fun MaterialScope.cardRow(row: CardEntry.Row, colors: CardColors): LayoutElement {
        val picture = row.icon?.let { createImage(it, colors.secondaryIconColor) }
        val parts = buildList {
            if (picture != null) {
                add(icon(picture, width = dp(16f), height = dp(16f), tintColor = colors.secondaryIconColor))
                add(spacer(width = dp(6f)))
            }
            add(
                box(
                    text(row.text.toLayoutString(now), typography = Typography.BODY_MEDIUM, color = colors.titleColor, maxLines = 1),
                    width = expand(),
                    height = expand(),
                    horizontalAlignment = HORIZONTAL_ALIGN_START,
                    verticalAlignment = VERTICAL_ALIGN_CENTER,
                )
            )
            if (row.value != null) {
                add(spacer(width = dp(6f)))
                add(text(row.value.toLayoutString(now), typography = Typography.LABEL_MEDIUM, color = colors.contentColor, maxLines = 1))
            }
        }
        return row(*parts.toTypedArray(), width = expand(), height = expand(), verticalAlignment = VERTICAL_ALIGN_CENTER)
    }

    private fun MaterialScope.centeredIcon(icon: GlanceIcon?, colors: CardColors): LayoutElement {
        val picture = icon?.let { createImage(it, colors.secondaryIconColor) } ?: createImage(GlanceIcon.getAppDrawable(context))
        return icon(picture, width = dp(32f), height = dp(32f), tintColor = colors.secondaryIconColor)
    }

    private fun MaterialScope.container(
        onClick: Clickable, card: CardEntry, colors: CardColors, content: MaterialScope.(CardColors) -> LayoutElement,
    ): LayoutElement = container(onClick, description(card), colors, content)

    private fun MaterialScope.container(
        onClick: Clickable, description: String, colors: CardColors, content: MaterialScope.(CardColors) -> LayoutElement,
    ): LayoutElement = container(onClick, LayoutModifier.contentDescription(description), colors, content)

    private fun MaterialScope.container(
        onClick: Clickable, modifier: LayoutModifier, colors: CardColors, content: MaterialScope.(CardColors) -> LayoutElement,
    ): LayoutElement = card(
        onClick = onClick,
        modifier = modifier.background(colors.backgroundColor).clip(shapes.large),
        width = expand(),
        height = expand(),
        contentPadding = padding(horizontal = 12f, vertical = 8f),
    ) { content(colors) }

    private fun MaterialScope.edgeButton(button: CardEntry.Button): LayoutElement {
        val onClick = open(button.route, "button")
        val picture = button.icon?.let { createImage(it, colorScheme.onPrimary) }
        return if (picture != null) {
            iconEdgeButton(onClick, LayoutModifier.contentDescription(button.text)) { icon(picture) }
        } else {
            textEdgeButton(onClick, LayoutModifier.contentDescription(button.text)) { text(button.text.layoutString) }
        }
    }

    private fun MaterialScope.button(button: CardEntry.Button, id: String): LayoutElement {
        val onClick = open(button.route, id)
        val picture = button.icon?.let { createImage(it, colorScheme.onPrimary) }
        return if (picture != null) {
            iconButton(onClick, { icon(picture) }, LayoutModifier.contentDescription(button.text), width = expand(), height = expand())
        } else {
            val isShort = button.text.length <= 6
            textButton(
                onClick,
                {
                    if (isShort) {
                        text(button.text.layoutString, maxLines = 1)
                    } else {
                        text(button.text.layoutString, typography = Typography.LABEL_SMALL, maxLines = 2)
                    }
                },
                width = expand(),
                height = expand(),
            )
        }
    }

    // All of the card's texts: only its container can be focused, and a screen reader says nothing of what is in it.
    private fun description(card: CardEntry): LayoutModifier {
        if (card.description != null) {
            return LayoutModifier.contentDescription(card.description)
        }
        val texts = listOf(card.title) + listOfNotNull(card.valueText, card.body) + card.rows.flatMap { listOfNotNull(it.text, it.value) }
        val spoken = texts.joinToString(", ") { it.toStaticString(now) }
        val counting = if (texts.any { it.isTime }) texts.map { it.toDynamicString() }.reduce(::join) else null
        return LayoutModifier.contentDescription(spoken, counting)
    }

    private fun join(first: DynamicString, second: DynamicString) = first.concat(DynamicString.constant(", ")).concat(second)

    // A Tile gives its colors only to the app's drawables, so the icons that are drawn here have theirs already.
    private fun createImage(icon: GlanceIcon, color: LayoutColor): ImageResource? {
        val drawable = icon.getDrawable(context)
        if (drawable != 0) {
            return createImage(drawable)
        }
        val shape = icon.draw(context, ICON_PIXELS)?.extractAlpha() ?: return null
        val picture = Bitmap.createBitmap(ICON_PIXELS, ICON_PIXELS, Bitmap.Config.ARGB_8888)
        Canvas(picture).drawBitmap(shape, 0f, 0f, Paint().apply { this.color = color.staticArgb })
        val bytes = ByteArrayOutputStream()
        picture.compress(Bitmap.CompressFormat.PNG, 100, bytes)
        return imageResource(inlineImage = inlineImageResource(bytes.toByteArray(), ICON_PIXELS, ICON_PIXELS))
    }

    private fun createImage(drawable: Int): ImageResource = imageResource(androidImage = androidImageResource(drawable))

    // The app's page, or the app as its icon in the list of apps opens it.
    private fun open(route: String?, id: String): Clickable {
        val activity = checkNotNull(context.packageManager.getLaunchIntentForPackage(context.packageName)?.component) { "The app has no activity." }
        val extras = if (route != null) mapOf(ROUTE_EXTRA to ActionBuilders.stringExtra(route)) else emptyMap()
        return clickable(ActionBuilders.launchAction(activity, extras), id)
    }
}
