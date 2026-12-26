using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Messaging;

/// <summary>Adds IPhoneMessaging and the app's handlers to the app.</summary>
public static class MessagingServiceCollectionExtensions
{
    /// <summary>Adds IPhoneMessaging to the app's services, to inject it then.</summary>
    /// <remarks>
    /// <code>
    /// builder.Services.AddPhoneMessaging();
    /// </code>
    /// </remarks>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPhoneMessaging(this IServiceCollection services)
    {
        services.AddSingleton<IPhoneMessaging>(CreatePhoneMessaging);
        // Started with the app, not when a page first asks for it: WatchConnectivity and the Data Layer deliver only to
        // a session that listens, and the phone sees the watch app as reachable only then.
        services.AddHostedService<PhoneMessagingStartup>();
        return services;
    }

    /// <summary>Adds what the app does with what the phone sends.</summary>
    /// <typeparam name="THandler">The app's class.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPhoneMessageHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IPhoneMessageHandler
    {
        return services.AddTransient<IPhoneMessageHandler, THandler>();
    }

    /// <summary>Adds what the app does with a file from the phone.</summary>
    /// <typeparam name="THandler">The app's class.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddPhoneFileHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>(this IServiceCollection services)
        where THandler : class, IPhoneFileHandler
    {
        return services.AddTransient<IPhoneFileHandler, THandler>();
    }

    private static IPhoneMessaging CreatePhoneMessaging(IServiceProvider services)
    {
#if ANDROID
        return WearOS.WearOSDataLayerChannel.CreateMessaging(CreateInbox(services), services.GetRequiredService<WatchEvents>());
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS; the preview and tests run on a desktop.
        if (OperatingSystem.IsIOS())
        {
            return new WatchConnectivityPhoneMessaging(
                CreateInbox(services),
                services.GetRequiredService<WatchEvents>(),
                services.GetRequiredService<ILogger<WatchConnectivityPhoneMessaging>>());
        }

        var phone = services.GetService<ISimulatedPhone>();
        return phone is null
            ? new UnavailablePhoneMessaging()
            : SimulatedPhoneChannel.CreateMessaging(
                phone, CreateInbox(services), services.GetRequiredService<WatchEvents>(), services.GetRequiredService<ILogger<SimulatedPhoneChannel>>());
#endif
    }

    private static PhoneInbox CreateInbox(IServiceProvider services)
    {
        var folder = services.GetRequiredService<IFileSystem>().AppDataDirectory;
        return new PhoneInbox(services, services.GetRequiredService<WatchEvents>(), Path.Combine(folder, "Watchious", "phone"));
    }
}

// Creating the service starts it: WatchConnectivity's session, or the Data Layer's listeners.
internal sealed class PhoneMessagingStartup(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        services.GetRequiredService<IPhoneMessaging>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

// Where no phone can be connected, such as in a test on a computer.
internal sealed class UnavailablePhoneMessaging : IPhoneMessaging
{
    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    public event EventHandler<PhoneMessageReceivedEventArgs>? MessageReceived
    {
        add { }
        remove { }
    }

    public event EventHandler? ApplicationContextChanged
    {
        add { }
        remove { }
    }

    public event EventHandler<PhoneUserInfoReceivedEventArgs>? UserInfoReceived
    {
        add { }
        remove { }
    }

    public event EventHandler<PhoneFileReceivedEventArgs>? FileReceived
    {
        add { }
        remove { }
    }

    public event EventHandler<PhoneReachabilityChangedEventArgs>? ReachabilityChanged
    {
        add { }
        remove { }
    }

    public IReadOnlyDictionary<string, string> ReceivedApplicationContext => Empty;

    public Task<bool> IsPhoneReachableAsync()
    {
        return Task.FromResult(false);
    }

    public Task<bool> IsCompanionAppInstalledAsync()
    {
        return Task.FromResult(false);
    }

    public Task SendMessageAsync(IReadOnlyDictionary<string, string> message)
    {
        return Task.FromException(NoPhone());
    }

    public Task SendMessageWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken)
    {
        return Task.FromException(NoPhone());
    }

    public Task<IReadOnlyDictionary<string, string>> SendMessageWithReplyAsync(
        IReadOnlyDictionary<string, string> message,
        TimeSpan? timeout = null)
    {
        return Task.FromException<IReadOnlyDictionary<string, string>>(NoPhone());
    }

    public Task UpdateApplicationContextAsync(IReadOnlyDictionary<string, string> context)
    {
        return Task.FromException(NoPhone());
    }

    public Task TransferUserInfoAsync(IReadOnlyDictionary<string, string> userInfo)
    {
        return Task.FromException(NoPhone());
    }

    public Task<IPhoneFileTransfer> TransferFileAsync(string filePath, IReadOnlyDictionary<string, string>? metadata)
    {
        return Task.FromException<IPhoneFileTransfer>(NoPhone());
    }

    private static InvalidOperationException NoPhone()
    {
        return new InvalidOperationException("No phone can be connected here; phone messaging works on a watch.");
    }
}
