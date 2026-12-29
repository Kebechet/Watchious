using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Glance;

/// <summary>Adds complications, cards, toggles for the Control Center and the watch face to the app.</summary>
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
        CheckId(builder.Services.Select(service => (service.ImplementationInstance as ComplicationRegistration)?.Id), id, "complication");
        if (ComplicationDeclaration.All?.Any(declaration => declaration.Id == id) == false)
        {
            throw new InvalidOperationException(
                $"The app's project has no complication \"{id}\". Add <WatchiousComplication Include=\"{id}\" Title=\"...\" Types=\"ShortText\" /> to it.");
        }

        builder.Services.TryAddTransient<TProvider>();
        builder.Services.AddSingleton(new ComplicationRegistration(id, services => services.GetRequiredService<TProvider>()));
        AddContents<IComplications, Complications>(builder, services =>
            new Complications(services, GlanceSurface.CreateForComplications(services), ComplicationDeclaration.All, UpdatesAllAtStart));
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IInspectedGlance, Complications>(services => services.GetRequiredService<Complications>()));
        return builder;
    }

    /// <summary>Adds what one of the app's cards shows, and IGlanceCards, which updates it.</summary>
    /// <remarks>
    /// A card is a Tile on Wear OS, and a widget in the Smart Stack of an Apple Watch. The watch lists them without starting the app, so the
    /// project of the app has their names:
    /// <code>
    /// &lt;WatchiousGlanceCard Include="workouts" Title="Workouts" Description="Your last three workouts." Icon="Run" /&gt;
    ///
    /// builder.AddGlanceCard&lt;WorkoutsCard&gt;("workouts");
    /// </code>
    /// </remarks>
    /// <typeparam name="TProvider">The app's class. It gets the app's services in its constructor.</typeparam>
    /// <param name="builder">The app's builder.</param>
    /// <param name="id">The card's id, as in the project.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The app has added a card with this id already.</exception>
    /// <exception cref="InvalidOperationException">The project has cards, but none with this id.</exception>
    public static WatchiousAppBuilder AddGlanceCard<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>(
        this WatchiousAppBuilder builder, string id)
        where TProvider : class, IGlanceCardProvider
    {
        CheckId(builder.Services.Select(service => (service.ImplementationInstance as GlanceCardRegistration)?.Id), id, "card");
        if (GlanceCards.AllOfTheProject?.Contains(id) == false)
        {
            throw new InvalidOperationException(
                $"The app's project has no card \"{id}\". Add <WatchiousGlanceCard Include=\"{id}\" Title=\"...\" /> to it.");
        }

        builder.Services.TryAddTransient<TProvider>();
        builder.Services.AddSingleton(new GlanceCardRegistration(id, services => services.GetRequiredService<TProvider>()));
        AddContents<IGlanceCards, GlanceCards>(builder, services =>
            new GlanceCards(services, GlanceSurface.CreateForCards(services), GlanceCards.AllOfTheProject, UpdatesAllAtStart));
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IInspectedGlance, GlanceCards>(services => services.GetRequiredService<GlanceCards>()));
        return builder;
    }

    /// <summary>Adds what one of the app's toggles in the Control Center of an Apple Watch does, and IControlToggles, which updates it.</summary>
    /// <remarks>
    /// The watch lists an app's controls without starting it, so the project of the app has their names and icons:
    /// <code>
    /// &lt;WatchiousControlWidget Include="silent" Title="Silent" Icon="Bell" IsToggle="true" /&gt;
    ///
    /// builder.AddControlToggle&lt;SilentToggle&gt;("silent");
    /// </code>
    /// A control that opens a page or runs an app intent needs only the project's item. Wear OS has no place for an app's controls.
    /// </remarks>
    /// <typeparam name="TToggle">The app's class. It gets the app's services in its constructor.</typeparam>
    /// <param name="builder">The app's builder.</param>
    /// <param name="id">The toggle's id, as in the project.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The app has added a toggle with this id already.</exception>
    /// <exception cref="InvalidOperationException">The project has toggles, but none with this id.</exception>
    public static WatchiousAppBuilder AddControlToggle<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TToggle>(
        this WatchiousAppBuilder builder, string id)
        where TToggle : class, IControlToggle
    {
        CheckId(builder.Services.Select(service => (service.ImplementationInstance as ControlToggleRegistration)?.Id), id, "toggle");
        if (ControlToggles.AllOfTheProject?.Contains(id) == false)
        {
            throw new InvalidOperationException(
                $"The app's project has no toggle \"{id}\". Add <WatchiousControlWidget Include=\"{id}\" Title=\"...\" Icon=\"...\" IsToggle=\"true\" /> to it.");
        }

        builder.Services.TryAddTransient<TToggle>();
        builder.Services.AddSingleton(new ControlToggleRegistration(id, services => services.GetRequiredService<TToggle>()));
        AddContents<IControlToggles, ControlToggles>(builder, services =>
            new ControlToggles(services, GlanceSurface.CreateForControls(services), ControlToggles.AllOfTheProject, UpdatesAllAtStart));
        return builder;
    }

    /// <summary>Adds IWatchFace, with which the app puts its own watch face on the watch.</summary>
    /// <remarks>
    /// The face is a folder of the app's project, in the Watch Face Format. Wear OS 6 and later install it with the app, also without this:
    /// <code>
    /// &lt;WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Title="Today" /&gt;
    ///
    /// builder.AddWatchFace();
    /// </code>
    /// </remarks>
    /// <param name="builder">The app's builder.</param>
    /// <returns>The same builder.</returns>
    public static WatchiousAppBuilder AddWatchFace(this WatchiousAppBuilder builder)
    {
        builder.Services.TryAddSingleton<IWatchFace>(services => new WatchFace(services.GetRequiredService<IPermissions>(), WatchFace.CreateBackend(services)));
        return builder;
    }

    // In a Debug build (Kebechet.Watchious.Glance.targets).
    private static bool UpdatesAllAtStart => AppContext.TryGetSwitch("Watchious.UpdateGlanceAtStart", out var isOn) && isOn;

    private static void CheckId(IEnumerable<string?> added, string id, string noun)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (added.Contains(id))
        {
            throw new ArgumentException($"The app has two {noun}s with the id \"{id}\".", nameof(id));
        }
    }

    // Once, with the first complication, card or toggle.
    private static void AddContents<TService, TContents>(WatchiousAppBuilder builder, Func<IServiceProvider, TContents> create)
        where TService : class
        where TContents : GlanceContents, TService
    {
        if (builder.Services.Any(service => service.ServiceType == typeof(TContents)))
        {
            return;
        }

        builder.Services.AddSingleton(create);
        builder.Services.AddSingleton<TService>(services => services.GetRequiredService<TContents>());
        builder.Services.AddHostedService(services => services.GetRequiredService<TContents>());
    }
}
