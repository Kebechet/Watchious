namespace Watchious.Audio;

/// <summary>The watch can't play a sound: it is empty, broken, or of a format that the watch doesn't know.</summary>
/// <param name="message">What went wrong.</param>
/// <param name="innerException">The watch's own error.</param>
public sealed class FailedToLoadAudioException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>The watch doesn't record now, such as during a call.</summary>
/// <param name="message">What went wrong.</param>
/// <param name="innerException">The watch's own error.</param>
public sealed class FailedToStartRecordingException(string message, Exception? innerException = null) : Exception(message, innerException);
