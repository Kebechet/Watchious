namespace Watchious.Navigation;

// A stack of pages, shown with each platform's navigation: SwiftUI's NavigationStack (back button and edge swipe)
// on watchOS, swipe-to-dismiss and the back button on Wear OS. The page of the app (UseWatchiousApp) is the root.
//
// An event handler that awaited something may navigate too late: another page is on top by now, or its own was closed, such as
// after the second tap on a button that saves and then opens a page. That navigation does nothing.
public interface INavigation
{
    // The routes of the pages on the stack, the root page first.
    IReadOnlyList<string> Stack { get; }

    bool CanGoBack { get; }

    // Another page is about to be on top of the stack, and a handler can stop it with Cancel. When the user goes back with the watch's own
    // button or swipe, the screen shows that already, and a cancelled page comes back: a page that wants to be asked before that
    // overrides PageBase.OnBackButtonPressedAsync.
    event EventHandler<NavigatingEventArgs>? Navigating;

    // Another page is on top of the stack, as Stack says already: one was opened, or the user or the app went back. Raised before
    // the OnDisappearing and OnAppearing of the two pages.
    event EventHandler<NavigatedEventArgs>? Navigated;

    // Opens the page whose @page route matches, e.g. Navigation.GoToAsync(Routes.Workout(exerciseId: 5)). A query string fills the
    // page's [Parameter] properties of the same names ("/workout/5?isWarmup=true"). As in MAUI's Shell:
    //   "//home"    makes the page the root of the stack, in place of all others
    //   ".."        goes back, and "../.." twice
    //   "../next"   opens the page in place of the one on top
    Task GoToAsync(string route);

    // The parameters go to the page's [Parameter] properties as they are, next to the values in the route.
    Task GoToAsync(string route, IDictionary<string, object?> parameters);

    // Opens a page and waits until it closes. Returns what it passed to GoBackWithResultAsync, or the default when it closed in
    // another way, such as when the user went back. So a value type is best asked for as a nullable one (int?).
    Task<TResult?> GoToForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters = null);

    Task GoBackAsync();

    // For a page that was opened with GoToForResultAsync. No overload of GoBackAsync, which would make
    // OnClick="Navigation.GoBackAsync" ambiguous.
    Task GoBackWithResultAsync(object? result);

    Task GoBackToRootAsync();
}
