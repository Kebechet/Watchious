namespace Watchious.Navigation;

/// <summary>
/// A stack of pages, shown with each platform's navigation: SwiftUI's NavigationStack (back button and edge swipe) on watchOS,
/// swipe-to-dismiss and the back button on Wear OS. The page of the app (UseWatchiousApp) is the root.
/// </summary>
/// <remarks>
/// An event handler that awaited something may navigate too late: another page is on top by now, or its own was closed, such as
/// after the second tap on a button that saves and then opens a page. That navigation does nothing.
/// </remarks>
public interface INavigation
{
    /// <summary>The routes of the pages on the stack, the root page first and the modal ones among them.</summary>
    IReadOnlyList<string> Stack { get; }

    /// <summary>The routes of the open modal pages (PushModalAsync), the one that was opened first at the start.</summary>
    IReadOnlyList<string> ModalStack { get; }

    /// <summary>Whether there is a page under the one on top.</summary>
    bool CanGoBack { get; }

    /// <summary>Another page is about to be on top of the stack, and a handler can stop it with Cancel.</summary>
    /// <remarks>
    /// When the user goes back with the watch's own button or swipe, the screen shows that already, and a cancelled page comes
    /// back: a page that wants to be asked before that overrides PageBase.OnBackButtonPressedAsync.
    /// </remarks>
    event EventHandler<NavigatingEventArgs>? Navigating;

    /// <summary>
    /// Another page is on top of the stack, as Stack says already: one was opened, or the user or the app went back. Raised
    /// before the OnDisappearing and OnAppearing of the two pages.
    /// </summary>
    event EventHandler<NavigatedEventArgs>? Navigated;

    /// <summary>Opens the page whose @page route matches, e.g. Navigation.GoToAsync(Routes.Workout(exerciseId: 5)).</summary>
    /// <remarks>
    /// A query string fills the page's [Parameter] properties of the same names ("/workout/5?isWarmup=true"). As in MAUI's
    /// Shell, "//home" makes the page the root of the stack, in place of all others; ".." goes back, and "../.." twice;
    /// "../next" opens the page in place of the one on top.
    /// </remarks>
    /// <param name="route">The page's route.</param>
    /// <returns>A task that ends once the page is on the stack, not when it closes.</returns>
    Task GoToAsync(string route);

    /// <summary>Opens a page and gives it values that don't fit into a route.</summary>
    /// <param name="route">The page's route.</param>
    /// <param name="parameters">
    /// They go to the page's [Parameter] properties as they are, next to the values in the route.
    /// </param>
    /// <returns>A task that ends once the page is on the stack, not when it closes.</returns>
    Task GoToAsync(string route, IDictionary<string, object?> parameters);

    /// <summary>Opens a page and waits until it closes.</summary>
    /// <remarks>A value type is best asked for as a nullable one (int?).</remarks>
    /// <param name="route">The page's route.</param>
    /// <param name="parameters">
    /// They go to the page's [Parameter] properties as they are, next to the values in the route.
    /// </param>
    /// <returns>
    /// What the page passed to GoBackWithResultAsync, or the default when it closed in another way, such as when the user went
    /// back.
    /// </returns>
    Task<TResult?> GoToForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters = null);

    /// <summary>
    /// Opens a page for a task of its own, such as an onboarding or an editor: a sheet with a close button on watchOS, on Wear
    /// OS a page like any other.
    /// </summary>
    /// <remarks>
    /// It is on top of the stack too, so GoToAsync opens further pages on it, in the same sheet, and GoBackAsync closes it when
    /// there are none.
    /// </remarks>
    /// <param name="route">The page's route, as for GoToAsync, but it can't make the page the root.</param>
    /// <returns>A task that ends once the page is on the stack, not when it closes.</returns>
    Task PushModalAsync(string route);

    /// <summary>Opens a page for a task of its own, as the other PushModalAsync does.</summary>
    /// <param name="route">The page's route, as for GoToAsync.</param>
    /// <param name="parameters">
    /// They go to the page's [Parameter] properties as they are, next to the values in the route.
    /// </param>
    /// <returns>A task that ends once the page is on the stack, not when it closes.</returns>
    Task PushModalAsync(string route, IDictionary<string, object?> parameters);

    /// <summary>Opens a modal page and waits until it closes, as GoToForResultAsync does.</summary>
    /// <param name="route">The page's route.</param>
    /// <param name="parameters">
    /// They go to the page's [Parameter] properties as they are, next to the values in the route.
    /// </param>
    /// <returns>What the page passed to GoBackWithResultAsync, or the default when it closed in another way.</returns>
    Task<TResult?> PushModalForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters = null);

    /// <summary>Closes the modal page that was opened last, and the pages that were opened on it.</summary>
    /// <returns>A task that ends once they are closed.</returns>
    Task PopModalAsync();

    /// <summary>Closes the page on top of the stack. Does nothing on the root page.</summary>
    /// <returns>A task that ends once the page is closed.</returns>
    Task GoBackAsync();

    /// <summary>
    /// Closes a page that was opened with GoToForResultAsync or PushModalForResultAsync, and gives its opener the result.
    /// </summary>
    /// <remarks>No overload of GoBackAsync, which would make OnClick="Navigation.GoBackAsync" ambiguous.</remarks>
    /// <param name="result">What the opener gets.</param>
    /// <returns>A task that ends once the page is closed.</returns>
    Task GoBackWithResultAsync(object? result);

    /// <summary>Closes every page but the root.</summary>
    /// <returns>A task that ends once they are closed.</returns>
    Task GoBackToRootAsync();
}
