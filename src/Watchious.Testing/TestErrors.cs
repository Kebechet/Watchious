namespace Watchious.Testing;

// The screen doesn't have the control that a test looks for, or has several. The message has what it shows instead.
public sealed class ControlNotFoundException(string message) : Exception(message);

// The app threw an exception that it didn't catch, which is the InnerException. See WatchScreenOptions.ThrowsAppErrors.
public sealed class AppErrorException(Exception exception) : Exception($"The app threw an exception: {exception.Message}", exception);

// An exception of an app on a watch. Its text has the exception's own, with the stack trace.
public sealed class RemoteAppException(string text) : Exception(text.Split('\n')[0].Trim())
{
    public override string ToString()
    {
        return text;
    }
}
