using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Push;

/// <summary>Adds IPushNotifications and the app's handlers to the app.</summary>
public static class PushServiceCollectionExtensions
{
    /// <summary>Adds IPushNotifications to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddPushNotifications();
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPushNotifications(this IServiceCollection services)
    {
        services.AddSingleton<PushReceiver>();
        services.AddHostedService(provider => provider.GetRequiredService<PushReceiver>());
        services.AddSingleton<IPushNotifications>(CreatePushNotifications);
        return services;
    }

    /// <summary>Adds what the app does with a push.</summary>
    /// <typeparam name="THandler">The app's class.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPushHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IPushHandler
    {
        return services.AddTransient<IPushHandler, THandler>();
    }

    private static IPushNotifications CreatePushNotifications(IServiceProvider services)
    {
        var receiver = services.GetRequiredService<PushReceiver>();
#if ANDROID
        return new WearOS.FirebasePushNotifications(receiver, services.GetRequiredService<WatchiousTexts>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        return OperatingSystem.IsIOS() ? new ApplePushNotifications(receiver) : new UnavailablePushNotifications();
#endif
    }
}

// Where no push can come, such as the desktop preview.
internal sealed class UnavailablePushNotifications : IPushNotifications
{
    public event EventHandler<PushTokenChangedEventArgs>? TokenChanged
    {
        add { }
        remove { }
    }

    public event EventHandler<PushReceivedEventArgs>? NotificationReceived
    {
        add { }
        remove { }
    }

    public bool IsSupported => false;

    public Task<string> RegisterAsync(CancellationToken cancellationToken)
    {
        return Task.FromException<string>(new FeatureNotSupportedException("The preview has no push notifications; run the app on a watch or an emulator."));
    }

    public Task UnregisterAsync()
    {
        return Task.CompletedTask;
    }
}
