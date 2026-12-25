using System.ComponentModel;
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

    string? Title => null;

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

    // What the page is about, in a word or two. watchOS shows it beside the clock, and large on the first page. Wear OS shows it as the
    // header above the content of a List or ScrollView, and not at all on a page without one, where the clock has its place.
    public string? Title
    {
        get;
        set => Set(ref field, value);
    }

    async Task IPage.AppearAsync()
    {
        OnAppearing();
        var appearing = OnAppearingAsync();
        // As after Blazor's own methods: what changed until the first await shows at once, and the rest when it is done.
        StateHasChanged();
        if (!appearing.IsCompletedSuccessfully)
        {
            try
            {
                await appearing;
            }
            finally
            {
                StateHasChanged();
            }
        }
    }

    Task IPage.DisappearAsync()
    {
        OnDisappearing();
        return OnDisappearingAsync();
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
