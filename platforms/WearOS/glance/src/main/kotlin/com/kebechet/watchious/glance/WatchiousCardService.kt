package com.kebechet.watchious.glance

import android.util.Log
import androidx.concurrent.futures.ResolvableFuture
import androidx.wear.protolayout.ResourceBuilders.Resources
import androidx.wear.tiles.RequestBuilders.ResourcesRequest
import androidx.wear.tiles.RequestBuilders.TileRequest
import androidx.wear.tiles.TileBuilders.Tile
import androidx.wear.tiles.TileService
import com.google.common.util.concurrent.ListenableFuture
import org.json.JSONException
import java.io.IOException
import java.time.Instant

private const val LOG_TAG = "Watchious"

// TileService adds what the pictures are to it. It must not be empty: a renderer before 1.526, as on Wear OS 3 and 6, asks for the pictures
// once more when it has the Tile, and TileService only finds them again by a version with all of its parts.
private const val RESOURCES_VERSION = "1"

// Gives the watch one of the app's cards as a Tile, from what C# has written (WearOSGlanceSurface.cs). It has a process of its own, without
// .NET, so that a swipe to the Tile never waits for the app or uses the battery for its start.
//
// Android tells Tiles apart by their class, so the build writes a class for each of the app's cards, such as Card_today, with its label and
// its preview (WearOSGlanceFiles.cs in Watchious.Doctor).
abstract class WatchiousCardService(private val id: String) : TileService() {
    override fun onTileRequest(requestParams: TileRequest): ListenableFuture<Tile> {
        val timeline = CardTile(this, GlanceLabel.of(this), requestParams, Instant.now()).createTimeline(readCards())
        return ResolvableFuture.create<Tile>().apply { set(Tile.Builder().setResourcesVersion(RESOURCES_VERSION).setTileTimeline(timeline).build()) }
    }

    // Only for a Tile without pictures. TileService itself gives out those that are in the request's scope.
    override fun onTileResourcesRequest(requestParams: ResourcesRequest): ListenableFuture<Resources> =
        ResolvableFuture.create<Resources>().apply { set(Resources.Builder().setVersion(requestParams.version).build()) }

    private fun readCards(): List<CardEntry> = try {
        GlanceJson.readFile(this, "cards", id)?.let(CardEntry::readAll).orEmpty()
    } catch (exception: IOException) {
        warn(exception)
    } catch (exception: JSONException) {
        warn(exception)
    }

    private fun warn(exception: Exception): List<CardEntry> {
        Log.w(LOG_TAG, "The card $id can't be shown.", exception)
        return emptyList()
    }
}
