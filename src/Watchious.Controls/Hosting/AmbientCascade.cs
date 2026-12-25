using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Hosting;

// IAmbientMode.IsAmbient for the markup of any component:
//     [CascadingParameter(Name = "IsAmbient")]
//     public bool IsAmbient { get; set; }
// The service is asked only once a component has that parameter, as using it changes what Wear OS 5 and older do with the app.
internal sealed class AmbientCascade : IDisposable
{
    private readonly IServiceProvider _services;
    private IAmbientMode? _ambientMode;

    public AmbientCascade(IServiceProvider services)
    {
        _services = services;
        Source = new CascadingValueSource<bool>(nameof(IAmbientMode.IsAmbient), Observe, isFixed: false);
    }

    public CascadingValueSource<bool> Source { get; }

    public void Dispose()
    {
        if (_ambientMode is not null)
        {
            _ambientMode.AmbientModeChanged -= OnAmbientModeChanged;
        }
    }

    private bool Observe()
    {
        _ambientMode = _services.GetService<IAmbientMode>();
        if (_ambientMode is null)
        {
            return false;
        }

        _ambientMode.AmbientModeChanged += OnAmbientModeChanged;
        return _ambientMode.IsAmbient;
    }

    private async void OnAmbientModeChanged(object? sender, AmbientModeChangedEventArgs args)
    {
        await Source.NotifyChangedAsync(args.IsAmbient);
    }
}
