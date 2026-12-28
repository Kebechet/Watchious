import AVFoundation
import Foundation

// AVSpeechSynthesizer behind ITextToSpeech. Each utterance completes its C# call through its token: 1 when it was
// spoken, 0 when it was stopped.
final class WatchiousSpeech: NSObject, AVSpeechSynthesizerDelegate, @unchecked Sendable {
    static let shared = WatchiousSpeech()

    private let synthesizer = AVSpeechSynthesizer()
    private let lock = NSLock()
    // Matched by the utterance object: an ObjectIdentifier can come back for a later utterance once this one is freed.
    private var pending: [(utterance: AVSpeechUtterance, token: Int64, options: AVAudioSession.CategoryOptions)] = []

    override init() {
        super.init()
        synthesizer.delegate = self
    }

    // A voice by its identifier, or else by language. A negative pitch, volume or rate keeps the voice's own; pitch goes from 0
    // to 2, as in C#, and AVSpeechUtterance takes 0.5 to 2.
    func speak(
        _ text: String, voice: String?, language: String?, pitch: Float, volume: Float, rate: Float, options: AVAudioSession.CategoryOptions,
        token: Int64
    ) {
        let utterance = AVSpeechUtterance(string: text)
        if let voice, let named = AVSpeechSynthesisVoice(identifier: voice) {
            utterance.voice = named
        } else if let language, !language.isEmpty {
            utterance.voice = AVSpeechSynthesisVoice(language: language)
        }
        if pitch >= 0 {
            utterance.pitchMultiplier = max(0.5, min(2, pitch))
        }
        if volume >= 0 {
            utterance.volume = max(0, min(1, volume))
        }
        if rate >= 0 {
            utterance.rate = Self.platformRate(rate)
        }
        WatchiousAudioSession.shared.queue.async { [self] in
            lock.lock()
            pending.append((utterance, token, options))
            lock.unlock()
            useSession()
            synthesizer.speak(utterance)
        }
    }

    // After what was spoken before it.
    func stop() {
        WatchiousAudioSession.shared.queue.async { [self] in
            synthesizer.stopSpeaking(at: .immediate)
        }
    }

    // Apple's rates don't say how fast a voice is: 0.5 is its own speed, 1 four times that, and 0.1 two thirds of it. These two lines are
    // fitted to how long a sentence took, so that 2 is twice as fast, as on Wear OS.
    private static func platformRate(_ rate: Float) -> Float {
        let step: Float = rate < 1 ? 1.2 : 0.18
        return max(AVSpeechUtteranceMinimumSpeechRate, AVSpeechUtteranceDefaultSpeechRate + (rate - 1) * step)
    }

    // On the session's queue.
    private func useSession() {
        lock.lock()
        let options = pending.map(\.options)
        lock.unlock()
        do {
            try WatchiousAudioSession.shared.use(speech: options)
        } catch {
            // It speaks anyway, as far as the watch lets it.
            hostLog.error("The watch's audio session refused speech: \(error.localizedDescription, privacy: .public)")
        }
    }

    func speechSynthesizer(_ synthesizer: AVSpeechSynthesizer, didFinish utterance: AVSpeechUtterance) {
        complete(utterance, 1)
    }

    func speechSynthesizer(_ synthesizer: AVSpeechSynthesizer, didCancel utterance: AVSpeechUtterance) {
        complete(utterance, 0)
    }

    private func complete(_ utterance: AVSpeechUtterance, _ result: Int32) {
        lock.lock()
        let index = pending.firstIndex { $0.utterance === utterance }
        let token = index.map { pending.remove(at: $0).token }
        lock.unlock()
        WatchiousAudioSession.shared.queue.async { [self] in
            useSession()
        }
        if let token {
            WatchiousEssentialsCallbacks.shared.complete(token, result)
        }
    }
}

@_cdecl("watchious_speech_speak")
public func watchiousSpeechSpeak(
    _ text: UnsafePointer<CChar>,
    _ voice: UnsafePointer<CChar>?,
    _ language: UnsafePointer<CChar>?,
    _ pitch: Float,
    _ volume: Float,
    _ rate: Float,
    _ otherAudio: Int32,
    _ token: Int64
) {
    WatchiousSpeech.shared.speak(
        String(cString: text),
        voice: voice.map { String(cString: $0) },
        language: language.map { String(cString: $0) },
        pitch: pitch,
        volume: volume,
        rate: rate,
        options: WatchiousAudioSession.options(otherAudio),
        token: token)
}

@_cdecl("watchious_speech_stop")
public func watchiousSpeechStop() {
    WatchiousSpeech.shared.stop()
}

// The installed voices, one per line as "language\tname\tidentifier", from strdup, which C# frees.
@_cdecl("watchious_speech_voices")
public func watchiousSpeechVoices() -> UnsafeMutablePointer<CChar>? {
    let lines = AVSpeechSynthesisVoice.speechVoices().map { voice in
        "\(voice.language)\t\(voice.name)\t\(voice.identifier)"
    }
    return strdup(lines.joined(separator: "\n"))
}
