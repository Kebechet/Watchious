package com.kebechet.watchious.host

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.unit.toSize

// A List draws the rows at its edges smaller. Compose's own functions for the bounds that aren't cut off mix their place with their full size.
internal val SemanticsNode.scale: Float
    get() = layoutInfo.coordinates.run { localToRoot(Offset(100f, 0f)) - localToRoot(Offset.Zero) }.x / 100f

internal val SemanticsNode.drawnSize: Size
    get() = size.toSize() * scale

internal val SemanticsNode.drawnBounds: Rect
    get() = Rect(positionInRoot, drawnSize)
