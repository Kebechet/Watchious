namespace Watchious.AppIntents;

internal sealed record AppIntentRegistration(string Id, Func<IServiceProvider, IAppIntent> Create);
