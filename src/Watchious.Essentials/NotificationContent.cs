namespace Watchious.Essentials;

/// <summary>What a NotificationView shows: a notification that the watch has in front of the user.</summary>
/// <remarks>One of the app's own (ILocalNotifications), a server's push, or one of the iPhone app's.</remarks>
/// <param name="Id">The LocalNotification's Id. 0 for a push.</param>
/// <param name="Title">The title.</param>
/// <param name="CategoryId">The category that the view was added for.</param>
public sealed record NotificationContent(int Id, string Title, string CategoryId)
{
    /// <summary>The line under the title.</summary>
    public string? Subtitle { get; init; }

    /// <summary>The text.</summary>
    public string? Body { get; init; }

    /// <summary>The LocalNotification's Data, or the server's own values in a push. One of those that isn't a text is JSON.</summary>
    public IReadOnlyDictionary<string, string> Data { get; init; } = new Dictionary<string, string>();
}
