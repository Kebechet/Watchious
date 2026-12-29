using System.Globalization;
using Microsoft.AspNetCore.Components;
using Watchious.Controls;
using Watchious.Essentials;

namespace Watchious.Testing;

/// <summary>A notification that the app shows on the watch (ILocalNotifications).</summary>
public sealed class TestNotification
{
    private readonly TestWatch _watch;

    internal TestNotification(TestWatch watch, LocalNotification notification)
    {
        _watch = watch;
        Notification = notification;
    }

    /// <summary>The notification as the app sent it.</summary>
    public LocalNotification Notification { get; }

    /// <summary>The user opens it: the app's INotificationHandler runs, and the notification's Route opens.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public Task TapAsync()
    {
        return _watch.AnswerNotificationAsync(Notification.Id, null, null);
    }

    /// <summary>The user picks one of its actions, and writes a text for one that asks for it.</summary>
    /// <param name="actionId">The NotificationAction's Id.</param>
    /// <param name="text">What the user writes.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task ChooseAsync(string actionId, string? text = null)
    {
        ArgumentNullException.ThrowIfNull(actionId);
        return _watch.AnswerNotificationAsync(Notification.Id, actionId, text);
    }

    /// <summary>
    /// Finds the only control of a kind in the view that an Apple Watch shows in the notification (NotificationView), as
    /// WatchScreen.Find does on a page.
    /// </summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">There is none, or more than one, or the notification has no such view.</exception>
    public TestControl Find<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        var query = new ControlQuery(typeof(TControl), text, automationId);
        var found = FindAll(query);
        return found.Count == 1
            ? found[0]
            : throw new ControlNotFoundException(
                FindView() is null
                    ? $"The notification \"{Notification.Title}\" has no view. An Apple Watch shows one in those of a category that has one (builder.AddNotificationView)."
                    : $"The notification's view has {(found.Count == 0 ? "no" : $"{found.Count} of these:")} {query}. It shows:\n{Describe()}");
    }

    /// <summary>Finds the controls of a kind in the notification's view.</summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that they show.</param>
    /// <param name="automationId">Their AutomationId.</param>
    /// <returns>The controls, from top to bottom. Empty when there is none.</returns>
    public IReadOnlyList<TestControl> FindAll<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return FindAll(new ControlQuery(typeof(TControl), text, automationId));
    }

    /// <summary>What the notification's view shows.</summary>
    /// <returns>A control a line. Empty without a view.</returns>
    public string Describe()
    {
        var view = FindView();
        return view is null ? "" : _watch.Describe(view);
    }

    private IReadOnlyList<TestControl> FindAll(ControlQuery query)
    {
        var view = FindView();
        return view is null ? [] : _watch.FindAll(query, view);
    }

    private UiNode? FindView()
    {
        return _watch.FindNotification(Notification.Id.ToString(CultureInfo.InvariantCulture));
    }
}
