namespace Watchious.Glance;

internal sealed record GlanceCardRegistration(string Id, Func<IServiceProvider, IGlanceCardProvider> CreateProvider);
