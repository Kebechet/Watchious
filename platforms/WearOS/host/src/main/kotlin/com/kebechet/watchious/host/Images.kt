package com.kebechet.watchious.host

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.graphics.DefaultAlpha
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth
import androidx.compose.ui.unit.dp
import androidx.wear.compose.material3.LocalContentColor
import kotlin.math.roundToInt

// A system icon, or an app image, which Watchious.Sdk adds to the app as an Android drawable named like the file.
@Composable
internal fun WatchImage(node: UiNode, parent: LayoutParent, modifier: Modifier) {
    val tint = node.animated(node.attribute("TintColor")?.let { parseContentColor(it) })
    if (node.hasIcon()) {
        // An icon is square, so one side sets both, as SwiftUI's scaledToFit does.
        WatchIcon(node, side = node.dimension("WidthRequest") ?: node.dimension("HeightRequest"), modifier, tint = tint)
        return
    }

    val fillsWidth = parent != LayoutParent.ROW && node.isPictureAcrossWidth()
    val placeholder = appPicture(node.attribute("Placeholder"))
    val source = node.attribute("Source")
    val picture = when {
        source == null -> null
        PictureSource.isAddress(source) -> rememberPicture(node.pictureSource(source, fillsWidth))
        else -> appPicture(source)
    }
    val width = if (fillsWidth) Modifier.fillMaxWidth() else Modifier
    val painter = picture ?: placeholder
    if (painter == null) {
        if (LocalIsPlaceholder.current || (source != null && PictureSource.isAddress(source))) {
            // Its room, as far as the page gives it, so that nothing moves when it arrives.
            Spacer(modifier.then(width).placeholderBlock(PICTURE_BLOCK, LocalContentColor.current))
        }
        return
    }

    Image(
        painter = painter,
        contentDescription = null,
        modifier = modifier.then(width).pictureArea(painter.intrinsicSize).placeholderBlock(PICTURE_BLOCK, LocalContentColor.current),
        contentScale = node.contentScale(),
        alpha = if (tint == null && LocalIsAmbient.current) DIMMED_PICTURE_ALPHA else DefaultAlpha,
        colorFilter = tint?.let { ColorFilter.tint(it) },
    )
}

@Composable
internal fun appPicture(name: String?): Painter? {
    if (name.isNullOrEmpty()) {
        return null
    }
    val images = AppImages.source
    if (images != null) {
        return images.rememberPicture(name)
    }
    val context = LocalContext.current
    val resourceId = remember(name) { context.resources.getIdentifier(name, "drawable", context.packageName) }
    return if (resourceId == 0) null else painterResource(resourceId)
}

@Composable
private fun UiNode.pictureSource(address: String, fillsWidth: Boolean): PictureSource {
    val density = LocalDensity.current
    val configuration = LocalConfiguration.current
    return with(density) {
        val screen = Size(configuration.screenWidthDp.dp.toPx(), configuration.screenHeightDp.dp.toPx())
        PictureSource(
            address,
            width = dimension("WidthRequest")?.toPx() ?: if (fillsWidth) screen.width else null,
            height = dimension("HeightRequest")?.toPx(),
            attribute("Aspect"),
            screen,
            density.density,
        )
    }
}

// What a picture that fills a Card needs.
@Composable
internal fun acrossScreen(address: String): PictureSource {
    val density = LocalDensity.current
    val configuration = LocalConfiguration.current
    return with(density) {
        val screen = Size(configuration.screenWidthDp.dp.toPx(), configuration.screenHeightDp.dp.toPx())
        PictureSource(address, width = screen.width, height = null, "AspectFill", screen, density.density)
    }
}

internal fun UiNode.isPictureAcrossWidth(): Boolean =
    type == "Image" && !hasIcon() && attributes["WidthRequest"] == null && attributes["HorizontalOptions"] == "Fill"

private fun UiNode.contentScale(): ContentScale = when (val aspect = attribute("Aspect")) {
    null, "AspectFit" -> ContentScale.Fit
    "AspectFill" -> ContentScale.Crop
    "Fill" -> ContentScale.FillBounds
    "Center" -> ContentScale.None
    else -> {
        reportUnknownValue(aspect, "Aspect", type)
        ContentScale.Fit
    }
}

// The picture's own size, or less where there is less room. When one side is given, the other one follows the picture's proportions,
// which Compose does only for a picture that gets smaller.
private fun Modifier.pictureArea(picture: Size): Modifier = layout { measurable, constraints ->
    val width: Float
    val height: Float
    if (constraints.hasFixedWidth) {
        width = constraints.maxWidth.toFloat()
        height = width * picture.height / picture.width
    } else if (constraints.hasFixedHeight) {
        height = constraints.maxHeight.toFloat()
        width = height * picture.width / picture.height
    } else {
        val scale = minOf(1f, constraints.maxWidth / picture.width, constraints.maxHeight / picture.height)
        width = picture.width * scale
        height = picture.height * scale
    }
    val area = Constraints.fixed(constraints.constrainWidth(width.roundToInt()), constraints.constrainHeight(height.roundToInt()))
    val placeable = measurable.measure(area)
    layout(placeable.width, placeable.height) { placeable.place(0, 0) }
}
