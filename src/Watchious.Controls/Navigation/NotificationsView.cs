using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;
using Watchious.Essentials;

namespace Watchious.Navigation;

// The notifications that the watch shows with a view of the app's own (WatchiousAppBuilder.AddNotificationView), after the pages and the
// dialog in the NavigationStack element. They aren't on the app's screen: the host draws each in the notification with that Id.
internal sealed class NotificationsView : ComponentBase, IDisposable
{
    [Inject]
    private NotificationViews Notifications { get; set; } = default!;

    [Inject]
    private NotificationViewTypes Types { get; set; } = default!;

    public void Dispose()
    {
        Notifications.Changed -= OnNotificationsChanged;
    }

    protected override void OnInitialized()
    {
        Notifications.Changed += OnNotificationsChanged;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var notification in Notifications.Shown)
        {
            builder.OpenElement(0, "Notification");
            builder.SetKey(notification.Id);
            builder.AddAttribute(1, "Id", notification.Id.ToString(CultureInfo.InvariantCulture));
            builder.AddAttribute(2, "IsInteractive", notification.IsInteractive ? ProtocolValue.Of(true) : null);
            builder.OpenComponent<ErrorBoundary>(3);
            builder.AddComponentParameter(4, nameof(ErrorBoundary.ChildContent), Types.Build(notification.Content));
            builder.AddComponentParameter(5, nameof(ErrorBoundary.ErrorContent), (RenderFragment<Exception>)(_ => content => BuildTexts(content, notification.Content)));
            builder.CloseComponent();
            builder.CloseElement();
        }
    }

    // What the watch would show without the view, for one that failed: the user still has to read what the notification says.
    private static void BuildTexts(RenderTreeBuilder builder, NotificationContent notification)
    {
        BuildText(builder, notification.Title, TextStyle.Headline);
        BuildText(builder, notification.Subtitle, TextStyle.Body);
        BuildText(builder, notification.Body, TextStyle.Body);
    }

    private static void BuildText(RenderTreeBuilder builder, string? text, TextStyle style)
    {
        if (!string.IsNullOrEmpty(text))
        {
            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, nameof(Label.Style), style);
            builder.AddComponentParameter(2, nameof(Label.ChildContent), (RenderFragment)(label => label.AddContent(0, text)));
            builder.CloseComponent();
        }
    }

    private void OnNotificationsChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }
}

// Draws the view of a notification's category.
internal sealed class NotificationViewTypes(IReadOnlyDictionary<string, RenderFragment<NotificationContent>> views)
{
    public RenderFragment Build(NotificationContent notification)
    {
        return views[notification.CategoryId](notification);
    }
}
