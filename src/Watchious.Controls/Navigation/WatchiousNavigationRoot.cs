using System.ComponentModel;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Navigation;

// The renderer's root: a NavigationStack element with one Page element per page on the stack. Keeping the pages
// below the top one rendered keeps their state, so going back shows them as they were, as on both platforms.
// Each Page element carries the page's title and its background, resolved from the page (when it is an IPage) and the theme, and
// the NavigationStack the theme's colors; a change to either renders the root again. Each page has an error boundary of its own, so
// one that throws shows its error while the rest of the stack keeps working. The open dialog is after them, and then
// come the notifications that the app draws itself.
internal sealed class WatchiousNavigationRoot : ComponentBase, IDisposable
{
    private static readonly HashSet<string> AppearanceProperties =
    [
        nameof(IPage.Background), nameof(IPage.BackgroundColor), nameof(IPage.BackgroundAnimation), nameof(IPage.Title), nameof(IPage.IsBackEnabled),
        nameof(ITheme.PageBackground), nameof(ITheme.PageBackgroundColor),
        nameof(ITheme.Primary), nameof(ITheme.OnPrimary), nameof(ITheme.Surface), nameof(ITheme.Error),
        nameof(ITheme.UseDynamicColor), nameof(ITheme.FlowDirection),
    ];

    // The pages that are IPage, by navigation entry, whose PropertyChanged this root follows while they are open.
    private readonly Dictionary<long, IPage> _pages = [];
    private readonly Dictionary<long, PageErrorBoundary> _boundaries = [];
    // The pages that were asked whether the user may go back, and haven't answered yet.
    private readonly HashSet<IPage> _askedPages = [];
    // The page that was told last that it appeared, until it is told that it disappeared.
    private (long EntryId, IPage Page)? _shown;
    private int _cancelledBackCount;

    [Inject]
    private NavigationService Navigation { get; set; } = default!;

    [Inject]
    private ITheme Theme { get; set; } = default!;

    [Inject]
    private ErrorReporter Errors { get; set; } = default!;

    [Inject]
    private WatchiousTexts Texts { get; set; } = default!;

    [Inject]
    private FontCollection Fonts { get; set; } = default!;

    // Blazor disposes the root before the pages in it.
    public void Dispose()
    {
        Navigation.Changed -= OnNavigationChanged;
        Theme.PropertyChanged -= OnAppearanceChanged;
        HideShownPage();
        _boundaries.Clear();
        foreach (var page in _pages.Values)
        {
            page.PropertyChanged -= OnAppearanceChanged;
        }

        _pages.Clear();
    }

    protected override void OnInitialized()
    {
        Navigation.Changed += OnNavigationChanged;
        Theme.PropertyChanged += OnAppearanceChanged;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "NavigationStack");
        builder.AddAttribute(1, "onback", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeBack));
        builder.AddAttribute(2, "Primary", Theme.Primary?.ToProtocol());
        builder.AddAttribute(3, "OnPrimary", (Theme.OnPrimary ?? ReadableColor.On(null, Theme.Primary))?.ToProtocol());
        builder.AddAttribute(4, "Surface", Theme.Surface?.ToProtocol());
        builder.AddAttribute(5, "OnSurface", ReadableColor.On(null, Theme.Surface)?.ToProtocol());
        builder.AddAttribute(6, "Error", Theme.Error?.ToProtocol());
        builder.AddAttribute(7, "OnError", ReadableColor.On(null, Theme.Error)?.ToProtocol());
        builder.AddAttribute(8, "UseDynamicColor", Theme.UseDynamicColor ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(9, "ErrorText", Texts.FindError());
        builder.AddAttribute(10, "DismissText", Texts.FindDismiss());
        builder.AddAttribute(11, "BackText", Texts.FindBack());
        // Another number each time, for a host that has to show the pages again that the user has left.
        builder.AddAttribute(12, "CancelledBackCount", _cancelledBackCount == 0 ? null : ProtocolValue.Of(_cancelledBackCount));
        builder.AddAttribute(13, "FlowDirection", ToProtocol(Theme.FlowDirection));
        builder.AddAttribute(14, "Fonts", Fonts.ToProtocol());
        foreach (var entry in Navigation.Entries)
        {
            var page = _pages.GetValueOrDefault(entry.Id);
            // Of a page that failed, only its error is left, which the user can always leave.
            var backPage = HasFailed(entry.Id) ? null : page;
            builder.OpenElement(15, "Page");
            builder.SetKey(entry.Id);
            builder.AddAttribute(16, "Route", entry.Route);
            builder.AddAttribute(17, "IsModal", entry.IsModal ? ProtocolValue.Of(true) : null);
            builder.AddAttribute(18, "Background", PageBackground.Resolve(page, Theme));
            builder.AddAttribute(19, "BackgroundAnimation", page?.BackgroundAnimation?.ToProtocol());
            builder.AddAttribute(20, "Title", string.IsNullOrEmpty(page?.Title) ? null : page.Title);
            builder.AddAttribute(21, "IsBackEnabled", backPage?.IsBackEnabled is false ? ProtocolValue.Of(false) : null);
            builder.AddAttribute(22, "FlowDirection", ToProtocol(page?.FlowDirection));
            if (backPage?.HandlesBack is true && entry != Navigation.Entries[0])
            {
                builder.AddAttribute(23, "onbackpressed", EventCallback.Factory.Create<NativeEventArgs>(this, () => OnBackPressedAsync(entry.Id, backPage)));
            }

            builder.OpenComponent<PageErrorBoundary>(24);
            builder.AddComponentParameter(25, nameof(PageErrorBoundary.ChildContent), (RenderFragment)(content => BuildPage(content, entry)));
            builder.AddComponentParameter(26, nameof(PageErrorBoundary.HasFailedChanged), (Action)StateHasChanged);
            builder.AddComponentReferenceCapture(27, boundary => _boundaries[entry.Id] = (PageErrorBoundary)boundary);
            builder.CloseComponent();
            builder.CloseElement();
        }

        builder.OpenComponent<DialogView>(28);
        builder.CloseComponent();
        builder.OpenComponent<NotificationsView>(29);
        builder.CloseComponent();
        builder.CloseElement();
    }

    private static string? ToProtocol(FlowDirection? direction)
    {
        return direction is null or FlowDirection.MatchParent ? null : direction.ToString();
    }

    private void BuildPage(RenderTreeBuilder builder, NavigationEntry entry)
    {
        builder.OpenComponent<CascadingValue<IPageState>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<IPageState>.Value), entry.State);
        builder.AddComponentParameter(2, nameof(CascadingValue<IPageState>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<IPageState>.ChildContent), (RenderFragment)(content => BuildPageComponent(content, entry)));
        builder.CloseComponent();
    }

    private void BuildPageComponent(RenderTreeBuilder builder, NavigationEntry entry)
    {
        builder.OpenComponent(0, entry.PageType);
        foreach (var (name, value) in entry.Parameters)
        {
            builder.AddComponentParameter(1, name, value);
        }

        // Called once the page is created and initialized.
        builder.AddComponentReferenceCapture(2, instance => OnPageCreated(entry.Id, instance));
        builder.CloseComponent();
    }

    private void OnPageCreated(long entryId, object instance)
    {
        if (instance is not IPage page || _pages.GetValueOrDefault(entryId) == page)
        {
            return;
        }

        Forget(entryId);
        _pages[entryId] = page;
        page.PropertyChanged += OnAppearanceChanged;
        if (_shown?.EntryId == entryId)
        {
            // The page failed, and the user retries.
            _shown = null;
        }

        ShowTopPage();
        // What the page set in OnInitialized, before this, goes to the host in the same batch as the page.
        if (page.Background is not null || page.BackgroundColor is not null || !string.IsNullOrEmpty(page.Title) || !page.IsBackEnabled || page.HandlesBack)
        {
            StateHasChanged();
        }
    }

    private void OnNavigationChanged()
    {
        ShowTopPage();
        var openEntries = Navigation.Entries.Select(entry => entry.Id).ToHashSet();
        foreach (var entryId in _boundaries.Keys.Where(entryId => !openEntries.Contains(entryId)).ToList())
        {
            Forget(entryId);
            _boundaries.Remove(entryId);
        }

        StateHasChanged();
    }

    // Before the change is drawn: a page that comes back shows what it loads together with the change, and one that closes isn't
    // disposed yet. A page that was just opened isn't created yet, and appears in OnPageCreated.
    private void ShowTopPage()
    {
        if (FindTopPage() == _shown?.Page)
        {
            return;
        }

        HideShownPage();
        // Looked up again, as OnDisappearing may have opened or closed a page.
        var page = FindTopPage();
        if (page is not null && _shown is null)
        {
            var entryId = Navigation.Entries[^1].Id;
            _shown = (entryId, page);
            _ = CallPageAsync(entryId, page.AppearAsync);
        }
    }

    private void HideShownPage()
    {
        if (_shown is null)
        {
            return;
        }

        var (entryId, page) = _shown.Value;
        _shown = null;
        if (!HasFailed(entryId))
        {
            _ = CallPageAsync(entryId, page.DisappearAsync);
        }
    }

    private bool HasFailed(long entryId)
    {
        return _boundaries.GetValueOrDefault(entryId)?.HasFailed is true;
    }

    private IPage? FindTopPage()
    {
        var entryId = Navigation.Entries[^1].Id;
        return HasFailed(entryId) ? null : _pages.GetValueOrDefault(entryId);
    }

    private async Task CallPageAsync(long entryId, Func<Task> method)
    {
        Task? call = null;
        try
        {
            call = method();
            await call;
        }
        catch (Exception) when (call?.IsCanceled is true)
        {
            // As in Blazor's own lifecycle methods: the page stopped its work itself.
        }
        catch (Exception exception)
        {
            var boundary = _boundaries.GetValueOrDefault(entryId);
            if (boundary is not null)
            {
                await boundary.FailAsync(exception);
            }
            else
            {
                // The page was closed in the meantime, so nothing can show the error.
                Errors.ReportFromBoundary(exception);
            }
        }
    }

    private void Forget(long entryId)
    {
        if (_pages.Remove(entryId, out var page))
        {
            page.PropertyChanged -= OnAppearanceChanged;
        }
    }

    // A page or the theme may change on another thread than the renderer's. A page that raises PropertyChanged for its
    // own data doesn't re-render the root; an empty name means every property changed.
    private void OnAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (string.IsNullOrEmpty(args.PropertyName) || AppearanceProperties.Contains(args.PropertyName))
        {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    private void OnNativeBack(NativeEventArgs args)
    {
        if (int.TryParse(args.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var remainingPageCount))
        {
            var isShown = Navigation.OnNativeBack(remainingPageCount);
            if (!isShown)
            {
                _cancelledBackCount++;
            }
        }
    }

    // The host asks and shows the page as before, so nothing has to change there when the page stays.
    private async Task OnBackPressedAsync(long entryId, IPage page)
    {
        if (!page.IsBackEnabled || !_askedPages.Add(page))
        {
            return;
        }

        var staysOpen = true;
        try
        {
            await CallPageAsync(entryId, async () => staysOpen = await page.BackPressedAsync());
        }
        finally
        {
            _askedPages.Remove(page);
        }

        if (!staysOpen)
        {
            await Navigation.GoBackAsync();
        }
    }
}
