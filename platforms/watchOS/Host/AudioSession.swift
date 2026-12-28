import AVFAudio
import Foundation

// An app has one audio session for all of its audio. Speech.swift and the optional packages (Watchious.Audio's Audio.swift,
// Watchious.Media's Media.swift) tell here what they do, and it finds the settings that fit all of it: without that a beep would end the
// app's podcast.
final class WatchiousAudioSession: @unchecked Sendable {
    static let shared = WatchiousAudioSession()

    enum Media {
        case none
        case paused
        case playing
    }

    // What the app's sounds and speech want of its own media. The system does the same with the audio of other apps.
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
    private var speech: [AVAudioSession.CategoryOptions] = []
    private var isRecording = false
    private var media = Media.none
    // Whether it was here that the session became active.
    private var isActive = false
    private var level = MediaLevel.full
    private var levelChanged: (@Sendable (MediaLevel) -> Void)?

    // What the session does with the audio of other apps, for an OtherAudio of C#.
    static func options(_ otherAudio: Int32) -> AVAudioSession.CategoryOptions {
        switch otherAudio {
        case 1: .duckOthers
        case 2: []
        default: .mixWithOthers
        }
    }

    // For Audio.swift, on the queue: the options of each sound that plays.
    func use(sounds: [AVAudioSession.CategoryOptions], isRecording: Bool) throws {
        self.sounds = sounds
        self.isRecording = isRecording
        try update()
    }

    // For Speech.swift, on the queue: the options of each text that is spoken or waits for it.
    func use(speech: [AVAudioSession.CategoryOptions]) throws {
        self.speech = speech
        try update()
    }

    private func update() throws {
        defer {
            tellLevel()
        }
        let all = sounds + speech
        if isRecording {
            try session.setCategory(all.isEmpty ? .record : .playAndRecord, mode: .default)
        } else if media == .playing {
            // The media's session serves the rest too.
            return
        } else if !all.isEmpty {
            let options: AVAudioSession.CategoryOptions = all.contains([]) ? [] : all.contains(.duckOthers) ? .duckOthers : .mixWithOthers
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
                try? self.update()
            }
        }
    }

    // Other apps are quieter, or wait, as long as the session is active. One that only mixes has nothing to give back. Paused media
    // keeps it, or else the music of another app would begin.
    private func release() {
        if isActive, media == .none, session.categoryOptions != .mixWithOthers {
            isActive = false
            try? session.setActive(false, options: .notifyOthersOnDeactivation)
            // The category that an app has at first, for a sound of the app's own Swift code.
            try? session.setCategory(.soloAmbient)
        }
    }

    private func tellLevel() {
        let all = sounds + speech
        let level: MediaLevel = isRecording || all.contains([]) ? .silent : all.contains(.duckOthers) ? .quiet : .full
        if level != self.level {
            self.level = level
            levelChanged?(level)
        }
    }
}
