import AVFoundation
import Foundation
import NowPlaying
import Observation

// AVQueuePlayer and the Now Playing framework for Watchious.Media (watchOS/AppleMedia.cs).

// The number of the last queue or jump (IMediaBackend in C#), a MediaPlayerState, the item's index, and the position and duration in seconds.
// The duration is -1 while the watch doesn't know it.
public typealias WatchiousMediaChangedCallback = @convention(c) (Int32, Int32, Int32, Double, Double) -> Void
// The same number, a WatchiousMediaEvent, and why.
public typealias WatchiousMediaEventCallback = @convention(c) (Int32, Int32, UnsafePointer<CChar>?) -> Void

// The numbers are in AppleMedia.cs too.
private enum WatchiousMediaEvent: Int32 {
    case ended = 0
    case failed = 1
    case refused = 2
}

// The numbers of MediaPlayerState in C#.
private enum WatchiousMediaState: Int32 {
    case none = 0
    case opening = 1
    case buffering = 2
    case playing = 3
    case paused = 4
    case stopped = 5
    case failed = 6
}

// As AppleMediaItem in C#.
private struct WatchiousMediaItem: Decodable {
    let source: String
    let title: String?
    let artist: String?
    let artwork: String?

    // A file of the app has only its path in the app.
    static func url(_ address: String) -> URL {
        if let url = URL(string: address), url.scheme != nil {
            return url
        }
        return Bundle.main.bundleURL.appending(path: address)
    }
}

// What the watch's media controls, a paired iPhone and headphones show and turn.
@Observable
@MainActor
private final class WatchiousNowPlaying: MediaSessionRepresentable {
    let id = "watchious.media"
    var content: (any MediaContentRepresentable)?
    var playbackSnapshot: MediaPlaybackSnapshot?
    var commands: [MediaCommand] = []
}

@MainActor
private final class WatchiousMedia {
    static let shared = WatchiousMedia()

    // Further in, "previous" goes back to the item's beginning, as SkipToPrevious in C#.
    private static let previousLimit = 3.0

    private let player = AVQueuePlayer()
    private var changed: WatchiousMediaChangedCallback?
    private var happened: WatchiousMediaEventCallback?
    private var observations: [NSKeyValueObservation] = []
    private var notifications: [any NSObjectProtocol] = []
    private var tokens: [NotificationCenter.ObservationToken] = []

    private var request: Int32 = 0
    private var queue: Int32 = 0
    private var items: [WatchiousMediaItem] = []
    private var index = 0
    // Where the current item begins once it is loaded, or where a seek goes.
    private var position = 0.0
    private var isAtPosition = false
    // The current item and the one after it, which the player loads ahead. It throws one that fails out of its own queue.
    private var loaded: [(index: Int, item: AVPlayerItem, status: NSKeyValueObservation)] = []

    private var isWanted = false
    private var isActive = false
    // By a sound or a recording of the app itself, after which it goes on.
    private var isSilenced = false
    private var isInterrupted = false
    private var hasFailed = false
    private var pendingSeeks = 0
    private var attempt = 0

    private var speed: Float = 1
    private var isLooping = false
    private var skipInterval = 0.0

    private var nowPlaying: WatchiousNowPlaying?
    private var session: MediaSession<WatchiousNowPlaying>?

    func start(_ changed: @escaping WatchiousMediaChangedCallback, _ happened: @escaping WatchiousMediaEventCallback) {
        self.changed = changed
        self.happened = happened
        observations = [
            player.observe(\.currentItem) { _, _ in onMain { WatchiousMedia.shared.itemChanged() } },
            player.observe(\.currentItem?.duration) { _, _ in onMain { WatchiousMedia.shared.tell(isNewContent: true) } },
            player.observe(\.timeControlStatus) { _, _ in onMain { WatchiousMedia.shared.controlChanged() } },
        ]
        let center = NotificationCenter.default
        notifications = [
            center.addObserver(forName: AVPlayerItem.didPlayToEndTimeNotification, object: nil, queue: nil) { notification in
                let item = notification.object as? AVPlayerItem
                onMain { WatchiousMedia.shared.itemEnded(item) }
            },
            center.addObserver(forName: AVPlayerItem.failedToPlayToEndTimeNotification, object: nil, queue: nil) { notification in
                let item = notification.object as? AVPlayerItem
                let error = notification.userInfo?[AVPlayerItemFailedToPlayToEndTimeErrorKey] as? any Error
                onMain { WatchiousMedia.shared.fail(item, error) }
            },
        ]
        tokens = [
            center.addObserver(of: AVAudioSession.sharedInstance(), for: .didBecomeInactive) { message in
                // The other reason is WatchiousAudioSession.release().
                if case .systemInterruption = message.deactivationResult {
                    WatchiousMedia.shared.interrupt()
                }
            },
            center.addObserver(of: AVAudioSession.sharedInstance(), for: .resumptionRecommendation) { message in
                if message.recommendation == .shouldResume {
                    WatchiousMedia.shared.resume()
                }
            },
        ]
        WatchiousAudioSession.shared.setLevelChanged { level in
            onMain { WatchiousMedia.shared.setLevel(level) }
        }
    }

    // MARK: From C#

    func setQueue(_ request: Int32, _ items: [WatchiousMediaItem], index: Int, position: Double) {
        close()
        self.request = request
        queue = request
        self.items = items
        self.index = index
        self.position = position
    }

    func play() {
        guard !items.isEmpty, !isWanted else {
            return
        }
        if loaded.isEmpty || hasFailed {
            load(index, at: readPosition())
        }
        isWanted = true
        isInterrupted = false
        tell()
        activate()
    }

    func pause() {
        guard isWanted || isInterrupted else {
            return
        }
        halt()
        tell()
    }

    func stop() {
        close()
        position = 0
        tell()
    }

    func seek(_ request: Int32, _ index: Int, to position: Double) {
        self.request = max(self.request, request)
        seek(index, to: position)
    }

    private func seek(_ index: Int, to position: Double) {
        guard items.indices.contains(index) else {
            return
        }
        if loaded.isEmpty {
            self.index = index
            self.position = position
        } else if index != self.index || hasFailed {
            load(index, at: position)
            startWhenReady()
        } else {
            self.position = position
            isAtPosition = false
            startWhenReady()
        }
        tell(isNewContent: true)
    }

    func apply(speed: Float, isLooping: Bool, skipInterval: Double) {
        self.speed = speed
        self.isLooping = isLooping
        self.skipInterval = skipInterval
        player.defaultRate = speed
        if player.rate != 0 {
            player.rate = speed
        }
        loadNext()
        updateCommands()
        tell()
    }

    // MARK: The player

    private func load(_ index: Int, at position: Double) {
        player.pause()
        player.removeAllItems()
        loaded = []
        self.index = index
        self.position = position
        isAtPosition = false
        pendingSeeks = 0
        hasFailed = false
        append(index)
        loadNext()
    }

    private func append(_ index: Int) {
        let item = AVPlayerItem(url: WatchiousMediaItem.url(items[index].source))
        loaded.append((index, item, item.observe(\.status) { item, _ in onMain { WatchiousMedia.shared.statusChanged(item) } }))
        player.insert(item, after: nil)
    }

    private func loadNext() {
        guard let current = loaded.first else {
            return
        }
        for next in loaded.dropFirst() {
            player.remove(next.item)
        }
        loaded = [current]
        if let next = nextIndex {
            append(next)
        }
    }

    private var nextIndex: Int? {
        index + 1 < items.count ? index + 1 : isLooping ? 0 : nil
    }

    private func activate() {
        attempt += 1
        let attempt = attempt
        Task {
            var reason = "The watch has no headphones."
            do {
                isActive = try await WatchiousAudioSession.shared.activateMedia()
            } catch {
                isActive = false
                reason = error.localizedDescription
            }
            guard attempt == self.attempt, isWanted else {
                return
            }
            guard isActive else {
                halt()
                tell()
                tell(.refused, reason)
                return
            }
            // Apple asks for an active audio session before.
            await publish()
            startWhenReady()
        }
    }

    // A player item takes a seek only once it is ready.
    private func startWhenReady() {
        guard let item = loaded.first?.item, item.status == .readyToPlay else {
            return
        }
        if !isAtPosition {
            isAtPosition = true
            if position > 0 || item.currentTime().seconds > 0 {
                pendingSeeks += 1
                item.seek(to: CMTime(seconds: position, preferredTimescale: 600), toleranceBefore: .zero, toleranceAfter: .zero) { _ in
                    onMain { WatchiousMedia.shared.seekEnded(item) }
                }
            }
        }
        if isWanted, isActive, !isSilenced, pendingSeeks == 0 {
            player.play()
        }
    }

    private func seekEnded(_ item: AVPlayerItem) {
        guard item === loaded.first?.item else {
            return
        }
        pendingSeeks -= 1
        startWhenReady()
        tell()
    }

    // The app doesn't want to play any more, or can't.
    private func halt() {
        position = readPosition()
        isWanted = false
        isInterrupted = false
        attempt += 1
        player.pause()
        WatchiousAudioSession.shared.setMedia(.paused)
    }

    private func close() {
        isWanted = false
        isActive = false
        isInterrupted = false
        hasFailed = false
        pendingSeeks = 0
        attempt += 1
        player.pause()
        player.removeAllItems()
        loaded = []
        session = nil
        nowPlaying = nil
        WatchiousAudioSession.shared.setMedia(.none)
    }

    // MARK: What happens to it

    private func itemChanged() {
        guard loaded.count > 1, player.currentItem === loaded[1].item else {
            return
        }
        if loaded[0].item.status == .failed {
            fail(loaded[0].item, loaded[0].item.error)
            return
        }
        loaded.removeFirst()
        index = loaded[0].index
        position = 0
        isAtPosition = true
        pendingSeeks = 0
        loadNext()
        updateCommands()
        tell(isNewContent: true)
    }

    private func statusChanged(_ item: AVPlayerItem) {
        guard item === loaded.first?.item else {
            return
        }
        if item.status == .failed {
            fail(item, item.error)
        } else {
            startWhenReady()
            tell(isNewContent: true)
        }
    }

    // The watch pauses it itself, as when the headphones go away.
    private func controlChanged() {
        if player.timeControlStatus == .paused, isWanted, isActive, isAtPosition, pendingSeeks == 0, !isSilenced, player.currentItem?.status == .readyToPlay {
            halt()
        }
        tell()
    }

    private func itemEnded(_ item: AVPlayerItem?) {
        guard let item, item === loaded.first?.item else {
            return
        }
        if loaded.count == 1 {
            close()
            index = 0
            position = 0
            tell(.ended)
        } else if loaded[1].item.status == .failed {
            // Once more, now that it is its turn.
            load(loaded[1].index, at: 0)
            tell(isNewContent: true)
        }
    }

    private func fail(_ item: AVPlayerItem?, _ error: (any Error)?) {
        guard let item, item === loaded.first?.item, !hasFailed else {
            return
        }
        halt()
        isAtPosition = false
        hasFailed = true
        tell()
        tell(.failed, error?.localizedDescription ?? "The watch can't play it.")
    }

    private func interrupt() {
        guard isWanted else {
            return
        }
        halt()
        isInterrupted = true
        tell()
    }

    private func resume() {
        if isInterrupted {
            play()
        }
    }

    private func setLevel(_ level: WatchiousAudioSession.MediaLevel) {
        player.volume = level == .full ? 1 : 0.2
        let wasSilenced = isSilenced
        isSilenced = level == .silent
        if isSilenced {
            player.pause()
        } else if wasSilenced, isWanted {
            // A recording has changed the session.
            activate()
        }
        tell()
    }

    // MARK: Telling

    private func readPosition() -> Double {
        guard isAtPosition, pendingSeeks == 0, let item = loaded.first?.item else {
            return position
        }
        let seconds = item.currentTime().seconds
        return seconds.isFinite ? max(0, seconds) : position
    }

    private var duration: Double? {
        guard let seconds = loaded.first?.item.duration.seconds, seconds.isFinite else {
            return nil
        }
        return seconds
    }

    private var state: WatchiousMediaState {
        if items.isEmpty {
            return .none
        }
        if hasFailed {
            return .failed
        }
        if loaded.isEmpty {
            return .stopped
        }
        guard isWanted, !isSilenced else {
            return .paused
        }
        return switch player.timeControlStatus {
        case .playing: .playing
        case .waitingToPlayAtSpecifiedRate where loaded[0].item.status == .readyToPlay: .buffering
        default: .opening
        }
    }

    private func tell(isNewContent: Bool = false) {
        let state = state
        let position = readPosition()
        if let nowPlaying {
            let shown: MediaPlaybackSnapshot.PlaybackState = switch state {
            case .playing: .playing(rate: speed)
            case .opening, .buffering: .buffering
            case .paused where isInterrupted: .interrupted
            case .paused: .paused
            default: .stopped
            }
            nowPlaying.playbackSnapshot = MediaPlaybackSnapshot(
                state: shown, defaultPlaybackRate: speed, elapsedTime: position, timestamp: Date())
            if isNewContent {
                nowPlaying.content = createContent()
            }
        }
        changed?(request, state.rawValue, Int32(items.isEmpty ? -1 : index), position, duration ?? -1)
    }

    private func tell(_ event: WatchiousMediaEvent, _ reason: String? = nil) {
        if let reason {
            reason.withCString { happened?(request, event.rawValue, $0) }
        } else {
            happened?(request, event.rawValue, nil)
        }
    }

    // MARK: The watch's media controls

    private func publish() async {
        guard session == nil else {
            return
        }
        let nowPlaying = WatchiousNowPlaying()
        self.nowPlaying = nowPlaying
        updateCommands()
        tell(isNewContent: true)
        let session = MediaSession(nowPlaying)
        self.session = session
        do {
            try await session.requestToBecomeApplicationPrimary()
        } catch {
            hostLog.error("The watch's media controls don't show the app's media: \(error.localizedDescription, privacy: .public)")
        }
    }

    private func createContent() -> GenericContent {
        let item = items[index]
        let isLive = loaded.first?.item.status == .readyToPlay && duration == nil
        return GenericContent(
            id: "\(queue).\(index)",
            title: item.title ?? Bundle.main.object(forInfoDictionaryKey: "CFBundleDisplayName") as? String ?? "",
            subtitle: item.artist,
            type: .audio,
            duration: duration.map { .finite($0) } ?? (isLive ? .live : nil),
            artwork: item.artwork.map { address in
                Artwork(id: address) { size in
                    hostLog.error("PROBEART asked \(address, privacy: .public) \(size.width)")
                    let (data, _) = try await URLSession.shared.data(from: WatchiousMediaItem.url(address))
                    return try ArtworkRepresentation(data: data)
                }
            })
    }

    private func updateCommands() {
        guard let nowPlaying else {
            return
        }
        var commands: [MediaCommand] = [
            .play { hostLog.error("PROBECMD play"); WatchiousMedia.shared.play() },
            .pause { hostLog.error("PROBECMD pause"); WatchiousMedia.shared.pause() },
            .togglePlayPause { hostLog.error("PROBECMD toggle"); WatchiousMedia.shared.toggle() },
            .seekToPosition { position in WatchiousMedia.shared.seek(WatchiousMedia.shared.index, to: position) },
        ]
        if skipInterval > 0 {
            commands += [
                .skipForward(preferredIntervals: [skipInterval]) { interval in WatchiousMedia.shared.skip(interval) },
                .skipBackward(preferredIntervals: [skipInterval]) { interval in WatchiousMedia.shared.skip(-interval) },
            ]
        } else {
            commands += [
                .next { hostLog.error("PROBECMD goToNext"); WatchiousMedia.shared.goToNext() }.enabled(nextIndex != nil),
                .previous { hostLog.error("PROBECMD goToPrevious"); WatchiousMedia.shared.goToPrevious() },
            ]
        }
        nowPlaying.commands = commands
    }

    private func toggle() {
        if isWanted {
            pause()
        } else {
            play()
        }
    }

    private func skip(_ interval: Double) {
        let target = max(0, readPosition() + interval)
        seek(index, to: duration.map { min($0, target) } ?? target)
    }

    private func goToNext() {
        if let nextIndex {
            seek(nextIndex, to: 0)
        }
    }

    private func goToPrevious() {
        guard readPosition() <= Self.previousLimit else {
            seek(index, to: 0)
            return
        }
        seek(index > 0 ? index - 1 : isLooping ? items.count - 1 : index, to: 0)
    }
}

private func onMain(_ action: @escaping @MainActor () -> Void) {
    DispatchQueue.main.async {
        MainActor.assumeIsolated(action)
    }
}

@_cdecl("watchious_media_start")
public func watchiousMediaStart(_ changed: @escaping WatchiousMediaChangedCallback, _ happened: @escaping WatchiousMediaEventCallback) {
    onMain { WatchiousMedia.shared.start(changed, happened) }
}

@_cdecl("watchious_media_set_queue")
public func watchiousMediaSetQueue(_ request: Int32, _ items: UnsafePointer<CChar>, _ index: Int32, _ position: Double) {
    let items = (try? JSONDecoder().decode([WatchiousMediaItem].self, from: Data(String(cString: items).utf8))) ?? []
    onMain { WatchiousMedia.shared.setQueue(request, items, index: Int(index), position: position) }
}

@_cdecl("watchious_media_play")
public func watchiousMediaPlay() {
    onMain { WatchiousMedia.shared.play() }
}

@_cdecl("watchious_media_pause")
public func watchiousMediaPause() {
    onMain { WatchiousMedia.shared.pause() }
}

@_cdecl("watchious_media_stop")
public func watchiousMediaStop() {
    onMain { WatchiousMedia.shared.stop() }
}

@_cdecl("watchious_media_seek")
public func watchiousMediaSeek(_ request: Int32, _ index: Int32, _ position: Double) {
    onMain { WatchiousMedia.shared.seek(request, Int(index), to: position) }
}

@_cdecl("watchious_media_apply")
public func watchiousMediaApply(_ speed: Float, _ isLooping: Int32, _ skipInterval: Double) {
    onMain { WatchiousMedia.shared.apply(speed: speed, isLooping: isLooping != 0, skipInterval: skipInterval) }
}
