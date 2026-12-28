import AVFAudio
import Foundation

// AVAudioPlayer and AVAudioRecorder for Watchious.Audio (watchOS/AppleAudio.cs).

// The number that C# gave the sound or the recording, what happened to it (WatchiousAudioEvent), and why.
public typealias WatchiousAudioCallback = @convention(c) (Int64, Int32, UnsafePointer<CChar>?) -> Void

// The numbers are in AppleAudio.cs too.
private enum WatchiousAudioEvent: Int32 {
    case ended = 0
    case interrupted = 1
    case started = 2
    case failed = 3
}

private final class WatchiousSound: NSObject, AVAudioPlayerDelegate, @unchecked Sendable {
    let id: Int64
    let player: AVAudioPlayer
    // What the session does with the audio of other apps while it plays.
    let options: AVAudioSession.CategoryOptions

    init(id: Int64, player: AVAudioPlayer, options: AVAudioSession.CategoryOptions) {
        self.id = id
        self.player = player
        self.options = options
        super.init()
        player.delegate = self
        player.enableRate = true
    }

    func audioPlayerDidFinishPlaying(_ player: AVAudioPlayer, successfully flag: Bool) {
        WatchiousAudio.shared.finish(self, isComplete: flag)
    }
}

private final class WatchiousRecording: NSObject, AVAudioRecorderDelegate, @unchecked Sendable {
    let id: Int64
    let recorder: AVAudioRecorder

    init(id: Int64, recorder: AVAudioRecorder) {
        self.id = id
        self.recorder = recorder
        super.init()
        recorder.delegate = self
    }

    func audioRecorderEncodeErrorDidOccur(_ recorder: AVAudioRecorder, error: (any Error)?) {
        WatchiousAudio.shared.fail(self, error?.localizedDescription ?? "The recorder failed.")
    }
}

private final class WatchiousAudio: @unchecked Sendable {
    static let shared = WatchiousAudio()

    // Without this mode the watch ends a recording once the app isn't on the screen any more.
    static let canRecordInBackground = (Bundle.main.object(forInfoDictionaryKey: "UIBackgroundModes") as? [String])?.contains("audio") == true

    // Activating the session blocks, so everything happens here and never on the main thread.
    private let queue = DispatchQueue(label: "watchious.audio")
    private let session = AVAudioSession.sharedInstance()
    private var happened: WatchiousAudioCallback?
    private var interruptions: NotificationCenter.ObservationToken?
    private var sounds: [WatchiousSound] = []
    private var recordings: [WatchiousRecording] = []

    func setCallback(_ happened: @escaping WatchiousAudioCallback) {
        queue.async {
            self.happened = happened
            self.interruptions = NotificationCenter.default.addObserver(of: self.session, for: .didBecomeInactive) { message in
                // The other reason is release() below.
                if case .systemInterruption = message.deactivationResult {
                    WatchiousAudio.shared.interruptAll()
                }
            }
        }
    }

    // MARK: Sounds

    func play(_ sound: WatchiousSound) {
        queue.async {
            if !self.sounds.contains(sound) {
                self.sounds.append(sound)
            }
            do {
                try self.activate()
                if !sound.player.play() {
                    self.interrupt(sound, "The watch lets the app play nothing now.")
                }
            } catch {
                self.interrupt(sound, error.localizedDescription)
            }
        }
    }

    func pause(_ sound: WatchiousSound) {
        queue.async {
            sound.player.pause()
            self.sounds.removeAll { $0 === sound }
            self.release()
        }
    }

    func seek(_ sound: WatchiousSound, to position: Double) {
        queue.async {
            sound.player.currentTime = position
        }
    }

    func apply(_ sound: WatchiousSound, volume: Float, balance: Float, speed: Float, isLooping: Bool) {
        queue.async {
            sound.player.volume = volume
            sound.player.pan = balance
            sound.player.rate = speed
            sound.player.numberOfLoops = isLooping ? -1 : 0
        }
    }

    func finish(_ sound: WatchiousSound, isComplete: Bool) {
        queue.async {
            // Played again since then, or paused.
            guard !sound.player.isPlaying, self.sounds.contains(sound) else {
                return
            }
            if isComplete {
                self.sounds.removeAll { $0 === sound }
                self.release()
                self.tell(sound.id, .ended)
            } else {
                self.interrupt(sound, "The sound can't be played to its end.")
            }
        }
    }

    // MARK: Recordings

    func record(_ id: Int64, to file: URL, sampleRate: Int, bitRate: Int) {
        queue.async {
            do {
                let recorder = try AVAudioRecorder(url: file, settings: [
                    AVFormatIDKey: kAudioFormatMPEG4AAC,
                    AVSampleRateKey: sampleRate,
                    AVEncoderBitRateKey: bitRate,
                    AVNumberOfChannelsKey: 1,
                ])
                self.recordings.append(WatchiousRecording(id: id, recorder: recorder))
                try self.activate()
                if recorder.record() {
                    self.tell(id, .started)
                } else {
                    self.end(id)
                    self.tell(id, .failed, "The watch doesn't give the microphone now.")
                }
            } catch {
                self.end(id)
                self.tell(id, .failed, error.localizedDescription)
            }
        }
    }

    // Tells in any case, as C# waits for it.
    func stop(_ id: Int64) {
        queue.async {
            self.end(id)
            self.tell(id, .ended)
        }
    }

    func fail(_ recording: WatchiousRecording, _ reason: String) {
        queue.async {
            if self.end(recording.id) {
                self.tell(recording.id, .interrupted, reason)
            }
        }
    }

    // MARK: On the queue

    private func interrupt(_ sound: WatchiousSound, _ reason: String) {
        sound.player.pause()
        sounds.removeAll { $0 === sound }
        release()
        tell(sound.id, .interrupted, reason)
    }

    private func interruptAll() {
        queue.async {
            let reason = "The system interrupted the app's audio."
            let (sounds, recordings) = (self.sounds, self.recordings)
            // All at once, as release() activates the session again for what is left, and takes the audio back.
            self.sounds = []
            self.recordings = []
            sounds.forEach { $0.player.pause() }
            recordings.forEach { $0.recorder.stop() }
            self.release()
            sounds.forEach { self.tell($0.id, .interrupted, reason) }
            recordings.forEach { self.tell($0.id, .interrupted, reason) }
        }
    }

    // The file is complete then.
    @discardableResult
    private func end(_ id: Int64) -> Bool {
        guard let index = recordings.firstIndex(where: { $0.id == id }) else {
            return false
        }
        recordings.remove(at: index).recorder.stop()
        release()
        return true
    }

    private func activate() throws {
        if recordings.isEmpty {
            let options: AVAudioSession.CategoryOptions = sounds.contains { $0.options.isEmpty }
                ? []
                : sounds.contains { $0.options == .duckOthers } ? .duckOthers : .mixWithOthers
            try session.setCategory(.playback, mode: .default, options: options)
        } else {
            try session.setCategory(sounds.isEmpty ? .record : .playAndRecord, mode: .default)
        }
        try session.setActive(true)
    }

    // Other apps are quieter, or wait, as long as the session is active. One that only mixes has nothing to give back, and ending
    // it would cut off what Speech.swift says.
    private func release() {
        if !sounds.isEmpty || !recordings.isEmpty {
            try? activate()
        } else if session.categoryOptions != .mixWithOthers {
            try? session.setActive(false, options: .notifyOthersOnDeactivation)
            // The category that an app has at first: Speech.swift would be silent in the one of a recording.
            try? session.setCategory(.soloAmbient)
        }
    }

    private func tell(_ id: Int64, _ event: WatchiousAudioEvent, _ reason: String? = nil) {
        if let reason {
            reason.withCString { happened?(id, event.rawValue, $0) }
        } else {
            happened?(id, event.rawValue, nil)
        }
    }
}

@_cdecl("watchious_audio_set_callback")
public func watchiousAudioSetCallback(_ callback: @escaping WatchiousAudioCallback) {
    WatchiousAudio.shared.setCallback(callback)
}

@_cdecl("watchious_audio_can_record_in_background")
public func watchiousAudioCanRecordInBackground() -> Int32 {
    WatchiousAudio.canRecordInBackground ? 1 : 0
}

// The sound, which watchious_audio_close frees, or null when the watch can't play it. Either the bytes or the path is null.
// otherAudio is OtherAudio in C#.
@_cdecl("watchious_audio_open")
public func watchiousAudioOpen(
    _ id: Int64,
    _ bytes: UnsafePointer<UInt8>?,
    _ length: Int32,
    _ path: UnsafePointer<CChar>?,
    _ otherAudio: Int32
) -> UnsafeMutableRawPointer? {
    let player = if let bytes {
        try? AVAudioPlayer(data: Data(bytes: bytes, count: Int(length)))
    } else {
        try? AVAudioPlayer(contentsOf: URL(fileURLWithPath: String(cString: path!)))
    }
    guard let player else {
        return nil
    }
    let options: AVAudioSession.CategoryOptions = switch otherAudio {
    case 1: .duckOthers
    case 2: []
    default: .mixWithOthers
    }
    return Unmanaged.passRetained(WatchiousSound(id: id, player: player, options: options)).toOpaque()
}

private func sound(_ handle: UnsafeMutableRawPointer) -> WatchiousSound {
    Unmanaged<WatchiousSound>.fromOpaque(handle).takeUnretainedValue()
}

@_cdecl("watchious_audio_close")
public func watchiousAudioClose(_ handle: UnsafeMutableRawPointer) {
    WatchiousAudio.shared.pause(Unmanaged<WatchiousSound>.fromOpaque(handle).takeRetainedValue())
}

@_cdecl("watchious_audio_duration")
public func watchiousAudioDuration(_ handle: UnsafeMutableRawPointer) -> Double {
    sound(handle).player.duration
}

@_cdecl("watchious_audio_position")
public func watchiousAudioPosition(_ handle: UnsafeMutableRawPointer) -> Double {
    sound(handle).player.currentTime
}

@_cdecl("watchious_audio_apply")
public func watchiousAudioApply(_ handle: UnsafeMutableRawPointer, _ volume: Float, _ balance: Float, _ speed: Float, _ isLooping: Int32) {
    WatchiousAudio.shared.apply(sound(handle), volume: volume, balance: balance, speed: speed, isLooping: isLooping != 0)
}

@_cdecl("watchious_audio_play")
public func watchiousAudioPlay(_ handle: UnsafeMutableRawPointer) {
    WatchiousAudio.shared.play(sound(handle))
}

@_cdecl("watchious_audio_pause")
public func watchiousAudioPause(_ handle: UnsafeMutableRawPointer) {
    WatchiousAudio.shared.pause(sound(handle))
}

@_cdecl("watchious_audio_seek")
public func watchiousAudioSeek(_ handle: UnsafeMutableRawPointer, _ position: Double) {
    WatchiousAudio.shared.seek(sound(handle), to: position)
}

@_cdecl("watchious_audio_record")
public func watchiousAudioRecord(_ id: Int64, _ path: UnsafePointer<CChar>, _ sampleRate: Int32, _ bitRate: Int32) {
    WatchiousAudio.shared.record(id, to: URL(fileURLWithPath: String(cString: path)), sampleRate: Int(sampleRate), bitRate: Int(bitRate))
}

@_cdecl("watchious_audio_stop_recording")
public func watchiousAudioStopRecording(_ id: Int64) {
    WatchiousAudio.shared.stop(id)
}
