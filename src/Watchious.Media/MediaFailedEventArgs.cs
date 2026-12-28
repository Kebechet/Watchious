namespace Watchious.Media;

/// <summary>Why the current item of an IMediaPlayer can't be played.</summary>
/// <param name="errorMessage">What the watch says, for a log.</param>
public sealed class MediaFailedEventArgs(string errorMessage) : EventArgs
{
    /// <summary>What the watch says, for a log. It isn't meant for the user.</summary>
    public string ErrorMessage { get; } = errorMessage;
}
