package com.kebechet.watchious.host

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.constrainHeight
import androidx.compose.ui.unit.constrainWidth
import kotlin.math.roundToInt

// A system icon, or an app image, which Watchious.Sdk adds to the app as an Android drawable named like the file.
@Composable
internal fun WatchImage(node: UiNode, parent: LayoutParent, modifier: Modifier) {
    val tint = node.attribute("TintColor")?.let { parseColor(it) }
    if (node.hasIcon()) {
        // An icon is square, so one side sets both, as SwiftUI's scaledToFit does.
        WatchIcon(node, side = node.dimension("WidthRequest") ?: node.dimension("HeightRequest"), modifier, tint = tint)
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

    val painter = painterResource(resourceId)
    val width = if (parent != LayoutParent.ROW && node.isPictureAcrossWidth()) Modifier.fillMaxWidth() else Modifier
    Image(
        painter = painter,
        contentDescription = null,
        modifier = modifier.then(width).pictureArea(painter.intrinsicSize),
        contentScale = node.contentScale(),
        colorFilter = tint?.let { ColorFilter.tint(it) },
    )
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
