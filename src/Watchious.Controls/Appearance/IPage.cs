using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace Watchious.Controls;

// What the navigation reads from a page it opens, and sends to the watch as that page's settings. PageBase is the
// ready-made one; an app can write its own base class instead. Only a page the navigation opens counts: an IPage
// component used inside another page is just part of that page.
public interface IPage : INotifyPropertyChanged
{
    // MAUI's rule: Background wins over BackgroundColor, and either wins over the theme's (ITheme).
    Color? BackgroundColor { get; }

    Brush? Background { get; }

    // How the page gets from one background to the next. Without one it changes at once.
    Animation? BackgroundAnimation => null;

    string? Title => null;

    FlowDirection FlowDirection => FlowDirection.MatchParent;

    // Whether the watch's own ways back leave the page: Wear OS' swipe and back button, and watchOS' back button and edge swipe. The app
    // itself can always close it.
    bool IsBackEnabled => true;

    // Whether the page decides in BackPressedAsync what a way back does. Only such a page is asked, as the others close with the finger.
    bool HandlesBack => false;

    // The user wants to go back. True keeps the page.
    Task<bool> BackPressedAsync()
    {
        return Task.FromResult(false);
    }

    // The page became the top one of the stack: it was opened, and is created and initialized but not drawn yet, or the page above
    // it was closed. An exception shows as the page's error. Ignored for a component inside another page.
    Task AppearAsync()
    {
        return Task.CompletedTask;
    }

    // It isn't the top one any more: another page was opened, or this one is closed and will be disposed.
    Task DisappearAsync()
    {
        return Task.CompletedTask;
    }
}

// Watchious' counterpart of MAUI's ContentPage: a page inherits it (@inherits PageBase) and sets its properties in its
// code, for example in OnInitialized.
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class PageBase : ComponentBase, IPage
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Color? BackgroundColor
    {
        get;
        set => Set(ref field, value);
    }

    public Brush? Background
    {
        get;
        set => Set(ref field, value);
    }

    // How the page gets to a new Background, BackgroundColor or background of the theme. Set it before or with the background. Between
    // brushes of the same kind with as many stops, each stop moves to its new place and color, such as a glow that grows; others fade.
    public Animation? BackgroundAnimation
    {
        get;
        set => Set(ref field, value);
    }

    // What the page is about, in a word or two. watchOS shows it beside the clock, and large on the first page. Wear OS shows it as the
    // header above the content of a List or ScrollView, and not at all on a page without one, where the clock has its place.
    public string? Title
    {
        get;
        set => Set(ref field, value);
    }

    // For a page that isn't in the user's language, or to look at one the other way around.
    public FlowDirection FlowDirection
    {
        get;
        set => Set(ref field, value);
    }

    // MAUI's Shell.BackButtonBehavior. False keeps the user on the page until the app closes it, such as during a workout, so the page
    // needs a button for that. On the root page, it keeps Wear OS from closing the app.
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

    // MAUI's page lifecycle. The page is on top of the stack: after it was opened, OnInitialized first, and each time the page above
    // it was closed, natively too. The place to load what another page may have changed. Not called when the user comes back to
    // the app (IAppLifecycle), nor when a dialog closes.
    protected virtual void OnAppearing()
    {
    }

    protected virtual Task OnAppearingAsync()
    {
        return Task.CompletedTask;
    }

    // Another page covers this one, or it is closed. Called before the other page's OnAppearing, so that finds what is saved here
    // before the first await. A page that failed is only disposed.
    protected virtual void OnDisappearing()
    {
    }

    protected virtual Task OnDisappearingAsync()
    {
        return Task.CompletedTask;
    }

    // MAUI's OnBackButtonPressed, which a watch has to wait for: a page that overrides it is asked before the user leaves it with the
    // watch's back button or swipe, and may ask in turn ("Discard changes?"). True keeps the page. Not called for the root page, which
    // has nothing to go back to, nor when the app itself closes the page.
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
