using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What a List and a ScrollView have in common.</summary>
public abstract class ScrollableView : View
{
    private ScrollRequests _requests = new();

    private protected ScrollableView()
    {
    }

    /// <summary>
    /// Whether the page opens at the end of the content, such as at the newest message of a chat, and stays there when more
    /// comes. Once the user has scrolled away it stays where the user is.
    /// </summary>
    [Parameter]
    public bool StartsAtEnd { get; set; }

    /// <summary>Scrolls to the start of the content.</summary>
    /// <param name="isAnimated">Whether the user sees the way there.</param>
    /// <returns><inheritdoc cref="View.ScrollIntoViewAsync" path="/returns" /></returns>
    public Task ScrollToStartAsync(bool isAnimated = true)
    {
        return ScrollToAsync("Start", isAnimated);
    }

    /// <summary>Scrolls to the end of the content.</summary>
    /// <remarks>
    /// After new content, let the page render first, so that it is there to scroll to. An event handler does that by itself:
    /// <code>
    /// _messages.Add(message);
    /// await _list.ScrollToEndAsync();
    /// </code>
    /// </remarks>
    /// <param name="isAnimated">Whether the user sees the way there.</param>
    /// <returns><inheritdoc cref="View.ScrollIntoViewAsync" path="/returns" /></returns>
    public Task ScrollToEndAsync(bool isAnimated = true)
    {
        return ScrollToAsync("End", isAnimated);
    }

    private protected Task ScrollToAsync(string place, bool isAnimated)
    {
        var completion = _requests.StartAsync(place, isAnimated);
        if (_requests.IsWaiting)
        {
            StateHasChanged();
        }

        return completion;
    }

    // Three of them.
    private protected void AddScrollAttributes(RenderTreeBuilder builder, int sequence)
    {
        builder.AddAttribute(sequence, nameof(StartsAtEnd), StartsAtEnd ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(sequence + 1, "ScrollTo", _requests.ToProtocol());
        if (_requests.IsWaiting)
        {
            builder.AddAttribute(sequence + 2, "onscrolledto", EventCallback.Factory.Create<NativeEventArgs>(this, args => _requests.OnAnswer(args.Value)));
        }
    }

    private protected override void OnGone()
    {
        _requests.Leave();
        _requests = ScrollRequests.Gone;
    }
}
