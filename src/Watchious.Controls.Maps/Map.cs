using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Controls.Maps;

/// <summary>
/// MAUI's Map: Apple's map on an Apple Watch and Google's on Wear OS, with the Pins and Polylines in it. They need a
/// @using Watchious.Controls.Maps.
/// </summary>
/// <remarks>
/// <code>
/// &lt;Map @bind-IsFollowingUser="isFollowing" Description="Your walk"&gt;
///     &lt;Polyline Geopath="walk" /&gt;
///     &lt;Pin Location="car" Label="Car" /&gt;
/// &lt;/Map&gt;
/// </code>
/// Alone on its page or tab it takes the whole screen, under the time and the ToolbarItems. Beside other controls it takes the room that
/// they leave, and on a page that scrolls it needs a HeightRequest. It shows all of its pins and lines, until the app gives it a Region, it
/// follows the user, or the user moves it. The finger moves it, and the crown zooms.
/// </remarks>
public sealed class Map : NativeView, IDisposable
{
    private IDisposable? _simulation;
    private bool _wantedUser;
    private bool _wantedToFollow;
    private bool _hasToAsk;
    private bool _isUserAllowed;
    private bool _isDisposed;

    /// <summary>
    /// What the map shows. With @bind-Region it is also what the user has moved it to. Null for all of the pins and lines.
    /// </summary>
    [Parameter]
    public MapSpan? Region { get; set; }

    /// <summary>Runs after the user has moved the map or zoomed.</summary>
    [Parameter]
    public EventCallback<MapSpan?> RegionChanged { get; set; }

    /// <summary>Whether the map shows where the user is. It asks for the location then, which the app's project has to declare.</summary>
    [Parameter]
    public bool IsShowingUser { get; set; }

    /// <summary>
    /// Whether the map stays with the user, and shows where that is. It goes before the Region. A user who moves the map ends it, and with
    /// @bind-IsFollowingUser the app knows and can turn it on again.
    /// </summary>
    [Parameter]
    public bool IsFollowingUser { get; set; }

    /// <summary>Runs with false when the user has moved the map away, or refused the location.</summary>
    [Parameter]
    public EventCallback<bool> IsFollowingUserChanged { get; set; }

    /// <summary>Streets, or pictures from above.</summary>
    [Parameter]
    public MapType MapType { get; set; }

    /// <summary>Whether the user can move the map.</summary>
    [Parameter]
    public bool IsScrollEnabled { get; set; } = true;

    /// <summary>Whether the user can zoom.</summary>
    [Parameter]
    public bool IsZoomEnabled { get; set; } = true;

    /// <summary>The Pins and Polylines.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Inject]
    private IPermissions Permissions { get; set; } = null!;

    [Inject]
    private IServiceProvider Services { get; set; } = null!;

    /// <inheritdoc />
    protected override string ViewName => "Watchious.Map";

    /// <inheritdoc />
    protected override bool FillsScreen => true;

    /// <inheritdoc />
    protected override RenderFragment? Parts => ChildContent;

    private bool NeedsUser => IsShowingUser || IsFollowingUser;

    /// <summary>Ends what the map does with the user's position.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _simulation?.Dispose();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Again after a refusal too, once the app wants to follow the user again.
        _hasToAsk |= (NeedsUser && !_wantedUser) || (IsFollowingUser && !_wantedToFollow);
        _wantedUser = NeedsUser;
        _wantedToFollow = IsFollowingUser;
        base.OnParametersSet();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_hasToAsk)
        {
            return;
        }

        _hasToAsk = false;
        var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        if (_isDisposed)
        {
            return;
        }

        _isUserAllowed = status is PermissionStatus.Granted or PermissionStatus.Limited;
        if (!_isUserAllowed)
        {
            if (IsFollowingUser)
            {
                await IsFollowingUserChanged.InvokeAsync(false);
            }

            return;
        }

        // A real watch's map finds the user by itself. The preview's gets the position from its page.
        _simulation ??= Services.GetService<ISimulatedWatch>()?.Every(TimeSpan.FromSeconds(1), () => _ = InvokeAsync(StateHasChanged));
        StateHasChanged();
    }

    /// <inheritdoc />
    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        attributes.Add(nameof(MapType), MapType.ToString());
        attributes.Add(nameof(Region), Region is null ? null : MapText.Of(Region));
        attributes.Add(nameof(IsShowingUser), NeedsUser && _isUserAllowed);
        attributes.Add(nameof(IsFollowingUser), IsFollowingUser && _isUserAllowed);
        attributes.Add(nameof(IsScrollEnabled), IsScrollEnabled);
        attributes.Add(nameof(IsZoomEnabled), IsZoomEnabled);
        attributes.Add("UserLocation", ReadSimulatedLocation());
        if (RegionChanged.HasDelegate)
        {
            attributes.AddEvent("regionchanged", args => RegionChanged.InvokeAsync(MapText.ReadSpan(args.Value!)));
        }

        if (IsFollowingUserChanged.HasDelegate)
        {
            attributes.AddEvent("followingended", _ => IsFollowingUserChanged.InvokeAsync(false));
        }
    }

    private string? ReadSimulatedLocation()
    {
        if (!NeedsUser || _simulation is null)
        {
            return null;
        }

        var location = Services.GetRequiredService<ISimulatedWatch>().ReadUser().Location;
        return location is null ? null : MapText.Of(location);
    }
}
