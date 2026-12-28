using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.AppIntents;

/// <summary>Adds app intents to the app.</summary>
public static class WatchiousAppBuilderExtensions
{
    /// <summary>Adds what one of the app's intents does, which Siri and the Shortcuts app of an Apple Watch run.</summary>
    /// <remarks>
    /// The watch knows an app's intents without starting it, so the project of the app has their names and what the user can say:
    /// <code>
    /// &lt;WatchiousAppIntent Include="start_run" Title="Start run" Phrases="Start a run with {app}" Icon="Run" OpensApp="true" /&gt;
    ///
    /// builder.AddAppIntent&lt;StartRun&gt;("start_run");
    /// </code>
    /// </remarks>
    /// <typeparam name="TIntent">The app's class. It gets the app's services in its constructor.</typeparam>
    /// <param name="builder">The app's builder.</param>
    /// <param name="id">The intent's id, as in the project.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The app has added an intent with this id already.</exception>
    /// <exception cref="InvalidOperationException">The project has app intents, but none with this id.</exception>
    public static WatchiousAppBuilder AddAppIntent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TIntent>(
        this WatchiousAppBuilder builder, string id)
        where TIntent : class, IAppIntent
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (builder.Services.Any(service => (service.ImplementationInstance as AppIntentRegistration)?.Id == id))
        {
            throw new ArgumentException($"The app has two app intents with the id \"{id}\".", nameof(id));
        }

        if (AppIntentDeclaration.All?.Any(declaration => declaration.Id == id) == false)
        {
            throw new InvalidOperationException(
                $"The app's project has no app intent \"{id}\". Add <WatchiousAppIntent Include=\"{id}\" Title=\"...\" /> to it.");
        }

        builder.Services.TryAddTransient<TIntent>();
        builder.Services.AddSingleton(new AppIntentRegistration(id, services => services.GetRequiredService<TIntent>()));
        if (!builder.Services.Any(service => service.ServiceType == typeof(AppIntentRunner)))
        {
            builder.Services.AddSingleton(services => new AppIntentRunner(services, AppIntentDeclaration.All, CreateSystem(services)));
            builder.Services.AddHostedService(services => services.GetRequiredService<AppIntentRunner>());
        }

        return builder;
    }

    // Null where nobody runs them. The watchOS build runs .NET for iOS's runtime, which reports iOS.
    private static IAppIntentSystem? CreateSystem(IServiceProvider services)
    {
        if (OperatingSystem.IsIOS())
        {
            if (AppIntentDeclaration.All is null)
            {
                services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AppIntentRunner))
                    .LogWarning("Siri and the Shortcuts app don't know the app's intents: its project has no <WatchiousAppIntent>.");
            }

            return new AppleAppIntents();
        }

        var shortcuts = services.GetService<ISimulatedShortcuts>();
        return shortcuts is null ? null : new SimulatedAppIntents(services, shortcuts);
    }
}
