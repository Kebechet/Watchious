namespace Watchious.Testing;

/// <summary>
/// The screen doesn't have the control that a test looks for, or has several. The message has what it shows instead.
/// </summary>
/// <param name="message">What the test looked for, and what the screen shows.</param>
public sealed class ControlNotFoundException(string message) : Exception(message);

/// <summary>
/// The app threw an exception that it didn't catch, which is the InnerException. See WatchScreenOptions.ThrowsAppErrors.
/// </summary>
/// <param name="exception">The app's exception.</param>
public sealed class AppErrorException(Exception exception) : Exception($"The app threw an exception: {exception.Message}", exception);

/// <summary>An exception of an app on a watch.</summary>
/// <param name="text">The exception's own text, with the stack trace.</param>
public sealed class RemoteAppException(string text) : Exception(text.Split('\n')[0].Trim())
{
    /// <inheritdoc />
    public override string ToString()
    {
        return text;
    }
}
