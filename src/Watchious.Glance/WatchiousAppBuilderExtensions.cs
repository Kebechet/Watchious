using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Watchious.Hosting;

namespace Watchious.Glance;

/// <summary>Adds complications to the app.</summary>
public static class WatchiousAppBuilderExtensions
{
    /// <summary>Adds what one of the app's complications shows, and IComplications, which updates it.</summary>
    /// <remarks>
    /// The watch lists an app's complications without starting it, so the project of the app has their names and types:
    /// <code>
    /// &lt;WatchiousComplication Include="steps" Title="Steps" Types="ShortText;RangedValue" /&gt;
    ///
    /// builder.AddComplication&lt;StepsComplication&gt;("steps");
    /// </code>
    /// </remarks>
    /// <typeparam name="TProvider">The app's class. It gets the app's services in its constructor.</typeparam>
    /// <param name="builder">The app's builder.</param>
    /// <param name="id">The complication's id, as in the project.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The app has added a complication with this id already.</exception>
    /// <exception cref="InvalidOperationException">The project has complications, but none with this id.</exception>
    public static WatchiousAppBuilder AddComplication<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>(
        this WatchiousAppBuilder builder, string id)
        where TProvider : class, IComplicationProvider
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (builder.Services.Any(service => service.ImplementationInstance is ComplicationRegistration registration && registration.Id == id))
        {
            throw new ArgumentException($"The app has two complications with the id \"{id}\".", nameof(id));
        }

        if (ComplicationDeclaration.All?.Any(declaration => declaration.Id == id) == false)
        {
            throw new InvalidOperationException(
                $"The app's project has no complication \"{id}\". Add <WatchiousComplication Include=\"{id}\" Title=\"...\" Types=\"ShortText\" /> to it.");
        }

        builder.Services.TryAddTransient<TProvider>();
        builder.Services.AddSingleton(new ComplicationRegistration(id, services => services.GetRequiredService<TProvider>()));
        if (builder.Services.All(service => service.ServiceType != typeof(Complications)))
        {
            // In a Debug build (Kebechet.Watchious.Glance.targets).
            var updatesAllAtStart = AppContext.TryGetSwitch("Watchious.UpdateComplicationsAtStart", out var isOn) && isOn;
            builder.Services.AddSingleton(provider =>
                new Complications(provider, ComplicationSurface.Create(provider), ComplicationDeclaration.All, updatesAllAtStart));
            builder.Services.AddSingleton<IComplications>(provider => provider.GetRequiredService<Complications>());
            builder.Services.AddHostedService(provider => provider.GetRequiredService<Complications>());
        }

        return builder;
    }
}
