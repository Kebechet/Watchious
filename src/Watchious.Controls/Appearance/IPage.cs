using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace Watchious.Controls;

/// <summary>What the navigation reads from a page it opens, and sends to the watch as that page's settings.</summary>
/// <remarks>
/// PageBase is the ready-made one; an app can write its own base class instead. Only a page the navigation opens counts: an
/// IPage component used inside another page is just part of that page.
/// </remarks>
public interface IPage : INotifyPropertyChanged
{
    /// <summary>The color behind the page.</summary>
    /// <remarks>MAUI's rule: Background wins over BackgroundColor, and either wins over the theme's (ITheme).</remarks>
    Color? BackgroundColor { get; }

    /// <summary>The page's background, such as a gradient.</summary>
    Brush? Background { get; }

    /// <summary>How the page gets from one background to the next. Without one it changes at once.</summary>
    Animation? BackgroundAnimation => null;

    /// <summary>The title over the page. Null for none.</summary>
    string? Title => null;

    /// <summary>Which side the content of the page starts from. By default the theme's.</summary>
    FlowDirection FlowDirection => FlowDirection.MatchParent;

    /// <summary>
    /// Whether the watch's own ways back leave the page: Wear OS' swipe and back button, and watchOS' back button and edge
    /// swipe. The app itself can always close it.
    /// </summary>
    bool IsBackEnabled => true;

    /// <summary>
    /// Whether the page decides in BackPressedAsync what a way back does. Only such a page is asked, as the others close with
    /// the finger.
    /// </summary>
    bool HandlesBack => false;

    /// <summary>The user wants to go back.</summary>
    /// <returns>True keeps the page.</returns>
    Task<bool> BackPressedAsync()
    {
        return Task.FromResult(false);
    }

    /// <summary>
    /// The page became the top one of the stack: it was opened, and is created and initialized but not drawn yet, or the page
    /// above it was closed.
    /// </summary>
    /// <remarks>An exception shows as the page's error. Ignored for a component inside another page.</remarks>
    /// <returns>A task that ends with the page's work.</returns>
    Task AppearAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>It isn't the top one any more: another page was opened, or this one is closed and will be disposed.</summary>
    /// <returns>A task that ends with the page's work.</returns>
    Task DisappearAsync()
    {
        return Task.CompletedTask;
    }
}

/// <summary>
/// Watchious' counterpart of MAUI's ContentPage: a page inherits it (@inherits PageBase) and sets its properties in its code,
/// for example in OnInitialized.
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class PageBase : ComponentBase, IPage
{
    /// <summary>One of the page's settings has a new value, such as its Title.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The color behind the page.</summary>
    public Color? BackgroundColor
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>What is behind the page, such as a gradient. Wins over BackgroundColor.</summary>
    public Brush? Background
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>How the page gets to a new Background, BackgroundColor or background of the theme.</summary>
    /// <remarks>
    /// Set it before or with the background. Between brushes of the same kind with as many stops, each stop moves to its new
    /// place and color, such as a glow that grows; others fade.
    /// </remarks>
    public Animation? BackgroundAnimation
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>
    /// What the page is about, in a word or two. watchOS shows it beside the clock, and large on the first page.
    /// </summary>
    /// <remarks>
    /// Wear OS shows it as the header above the content of a List or ScrollView, and not at all on a page without one, where
    /// the clock has its place.
    /// </remarks>
    public string? Title
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>
    /// Which side the content starts from, for a page that isn't in the user's language, or to look at one the other way
    /// around.
    /// </summary>
    public FlowDirection FlowDirection
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>
    /// Whether the user can leave the page with the watch's back button or swipe: MAUI's Shell.BackButtonBehavior.
    /// </summary>
    /// <remarks>
    /// False keeps the user on the page until the app closes it, such as during a workout, so the page needs a button for that.
    /// On the root page, it keeps Wear OS from closing the app.
    /// </remarks>
    public bool IsBackEnabled
    {
        get;
        set => Set(ref field, value);
    } = true;

    bool IPage.HandlesBack => GetType()
        .GetMethod(nameof(OnBackButtonPressedAsync), BindingFlags.Instance | BindingFlags.NonPublic, [])?
        .DeclaringType != typeof(PageBase);

    async Task IPage.AppearAsync()
    {
        OnAppearing();
        await ShowChangesOfAsync(OnAppearingAsync());
    }

    Task IPage.DisappearAsync()
    {
        OnDisappearing();
        return OnDisappearingAsync();
    }

    async Task<bool> IPage.BackPressedAsync()
    {
        var pressed = OnBackButtonPressedAsync();
        await ShowChangesOfAsync(pressed);
        return await pressed;
    }

    /// <summary>
    /// The page is on top of the stack: after it was opened, OnInitialized first, and each time the page above it was closed,
    /// natively too.
    /// </summary>
    /// <remarks>
    /// MAUI's page lifecycle. The place to load what another page may have changed. Not called when the user comes back to the
    /// app (IAppLifecycle), nor when a dialog closes.
    /// </remarks>
    protected virtual void OnAppearing()
    {
    }

    /// <summary>As OnAppearing, for work that awaits something.</summary>
    /// <returns>A task that ends with the work. The page is drawn again then.</returns>
    protected virtual Task OnAppearingAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Another page covers this one, or it is closed. Called before the other page's OnAppearing, so that finds what is saved
    /// here before the first await. A page that failed is only disposed.
    /// </summary>
    protected virtual void OnDisappearing()
    {
    }

    /// <summary>As OnDisappearing, for work that awaits something.</summary>
    /// <returns>A task that ends with the work.</returns>
    protected virtual Task OnDisappearingAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// The user wants to leave the page with the watch's back button or swipe. The page may ask in turn ("Discard changes?").
    /// </summary>
    /// <remarks>
    /// MAUI's OnBackButtonPressed, which a watch has to wait for: a page that overrides it is asked before the user leaves it.
    /// Not called for the root page, which has nothing to go back to, nor when the app itself closes the page.
    /// </remarks>
    /// <returns>True keeps the page.</returns>
    protected virtual Task<bool> OnBackButtonPressedAsync()
    {
        return Task.FromResult(false);
    }

    // As after Blazor's own methods: what changed until the first await shows at once, and the rest when it is done.
    private async Task ShowChangesOfAsync(Task task)
    {
        StateHasChanged();
        if (!task.IsCompletedSuccessfully)
        {
            try
            {
                await task;
            }
            finally
            {
                StateHasChanged();
            }
        }
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
