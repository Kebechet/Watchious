namespace Watchious.Glance;

internal sealed record ControlToggleRegistration(string Id, Func<IServiceProvider, IControlToggle> CreateToggle);
