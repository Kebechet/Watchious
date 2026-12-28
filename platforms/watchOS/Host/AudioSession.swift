import AVFAudio
import Foundation

// An app has one audio session for all of its audio. The optional packages (Watchious.Audio's Audio.swift, Watchious.Media's
// Media.swift) tell here what they do, and it finds the settings that fit all of it: without that a beep would end the app's podcast.
final class WatchiousAudioSession: @unchecked Sendable {
    static let shared = WatchiousAudioSession()

    enum Media {
        case none
        case paused
        case playing
    }

    // What the app's sounds want of its own media. The system does the same with the audio of other apps.
    enum MediaLevel {
        case full
        case quiet
        case silent
    }

    // Activating the session blocks, so everything happens here and never on the main thread.
    let queue = DispatchQueue(label: "watchious.audio")

    private let session = AVAudioSession.sharedInstance()
    // On the queue only, as everything below.
    private var sounds: [AVAudioSession.CategoryOptions] = []
    private var isRecording = false
    private var media = Media.none
    // Whether it was here that the session became active.
    private var isActive = false
    private var level = MediaLevel.full
    private var levelChanged: (@Sendable (MediaLevel) -> Void)?

    // For Audio.swift, on the queue: the category options of each sound that plays.
    func use(sounds: [AVAudioSession.CategoryOptions], isRecording: Bool) throws {
        self.sounds = sounds
        self.isRecording = isRecording
        defer {
            tellLevel()
        }
        if isRecording {
            try session.setCategory(sounds.isEmpty ? .record : .playAndRecord, mode: .default)
        } else if media == .playing {
            // The media's session serves the sounds too.
            return
        } else if !sounds.isEmpty {
            let options: AVAudioSession.CategoryOptions = sounds.contains([]) ? [] : sounds.contains(.duckOthers) ? .duckOthers : .mixWithOthers
            try session.setCategory(.playback, mode: .default, options: options)
        } else {
            release()
            return
        }
        isActive = true
        try session.setActive(true)
    }

    // For Media.swift.
    func setLevelChanged(_ levelChanged: @escaping @Sendable (MediaLevel) -> Void) {
        queue.async {
            self.levelChanged = levelChanged
        }
    }

    // The watch asks the user for headphones when it has none. False when the user refuses, or else it throws.
    func activateMedia() async throws -> Bool {
        try await withCheckedThrowingContinuation { (configured: CheckedContinuation<Void, any Error>) in
            queue.async {
                self.media = .playing
                self.isActive = true
                configured.resume(with: Result {
                    try self.session.setCategory(.playback, mode: .default, policy: .longFormAudio, options: [])
                })
            }
        }
        return try await session.activate()
    }

    func setMedia(_ media: Media) {
        queue.async {
            guard self.media != .none else {
                return
            }
            self.media = media
            if media == .none {
                try? self.use(sounds: self.sounds, isRecording: self.isRecording)
            }
        }
    }

    // Other apps are quieter, or wait, as long as the session is active. One that only mixes has nothing to give back, and ending
    // it would cut off what Speech.swift says. Paused media keeps it, or else the music of another app would begin.
    private func release() {
        if isActive, media == .none, session.categoryOptions != .mixWithOthers {
            isActive = false
            try? session.setActive(false, options: .notifyOthersOnDeactivation)
            // The category that an app has at first: Speech.swift would be silent in the one of a recording.
            try? session.setCategory(.soloAmbient)
        }
    }

    private func tellLevel() {
        let level: MediaLevel = isRecording || sounds.contains([]) ? .silent : sounds.contains(.duckOthers) ? .quiet : .full
        if level != self.level {
            self.level = level
            levelChanged?(level)
        }
    }
}
