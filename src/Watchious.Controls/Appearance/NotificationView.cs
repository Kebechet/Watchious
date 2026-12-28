using Microsoft.AspNetCore.Components;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Controls;

/// <summary>
/// The base class of what an Apple Watch shows in a notification instead of its title and text, above its actions. The builder
/// adds one for the notifications of a category (WatchiousAppBuilder.AddNotificationView).
/// </summary>
/// <remarks>
/// <code>
/// @inherits NotificationView
/// &lt;Label&gt;@Notification.Title&lt;/Label&gt;
/// &lt;Label FontSize="40"&gt;@Notification.Data["set"]&lt;/Label&gt;
/// </code>
/// It is as high as its content, and watchOS scrolls it together with the actions, so it needs no List or ScrollView. While the
/// app is on the screen, watchOS shows a banner without it. Wear OS always shows the title and the text.
/// </remarks>
public abstract class NotificationView : ComponentBase
{
    /// <summary>The notification that the watch shows.</summary>
    [Parameter]
    [EditorRequired]
    public NotificationContent Notification { get; set; } = default!;
}
