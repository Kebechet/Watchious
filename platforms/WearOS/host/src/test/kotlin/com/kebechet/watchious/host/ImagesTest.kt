package com.kebechet.watchious.host

import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [36], qualifiers = "w227dp-h227dp-small-notlong-round-watch-xhdpi-keyshidden-nonav")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
internal class ImagesTest {
    @get:Rule
    val compose = createComposeRule()

    @Test
    fun imageThatIsNotLoaded_hasTheRoomThatThePageGivesIt() {
        val image = node("Image").with("Source", "https://watchious.invalid/photo.png")
        show(node("VStack", label("Above"), image.with("WidthRequest", "40").with("HeightRequest", "50"), label("Below")).with("Spacing", "0"))
        assertEquals(50f, heightBetweenLabels(), 1f)

        compose.runOnIdle { image.attributes.remove("HeightRequest") }

        assertEquals(0f, heightBetweenLabels(), 1f)
    }

    private fun heightBetweenLabels(): Float =
        (compose.onNodeWithText("Below").getUnclippedBoundsInRoot().top - compose.onNodeWithText("Above").getUnclippedBoundsInRoot().bottom).value

    private fun show(vararg content: UiNode) {
        val page = node("Page", *content).with("Route", "/")
        val root = node("#root", node("NavigationStack", page))
        compose.setContent { WatchiousScreen(root, error = null, onDismissError = {}, dispatch = { _, _, _ -> }) }
    }

    private var nextId = 0

    private fun node(type: String, vararg children: UiNode) = UiNode(nextId++, type).also { it.children.addAll(children) }

    private fun label(text: String) = node("Label", node(UiNode.TEXT_TYPE).also { it.text = text })

    private fun UiNode.with(name: String, value: String) = also { it.attributes[name] = value }
}
