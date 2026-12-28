namespace Watchious.Glance;

internal sealed record ComplicationRegistration(string Id, Func<IServiceProvider, IComplicationProvider> CreateProvider);
