namespace Watchious.Messaging;

// The messages of SendMessageWhenReachableAsync, in the order they were sent.
internal sealed class PhoneOutbox(IPhoneMessaging messaging)
{
    private readonly Lock _lock = new();
    private Task _last = Task.CompletedTask;

    // On Wear OS, ReachabilityChanged needs a phone app that advertises a capability, so the phone is also asked for now and
    // then, while a message waits.
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromSeconds(30);

    public Task SendWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var previous = _last;
            var sending = Task.Run(() => SendAfterAsync(previous, message, cancellationToken), CancellationToken.None);
            // Also of the previous one: a message that is given up while it waits doesn't let the next one past the first.
            _last = Task.WhenAll(previous, sending);
            return sending;
        }
    }

    private async Task SendAfterAsync(Task previous, IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken)
    {
        await previous.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        while (true)
        {
            await WaitForPhoneAsync(cancellationToken);
            try
            {
                await messaging.SendMessageAsync(message);
                return;
            }
            catch (InvalidOperationException)
            {
                // Gone again meanwhile, or the message itself is the problem.
                var isReachable = await messaging.IsPhoneReachableAsync();
                if (isReachable)
                {
                    throw;
                }
            }
        }
    }

    private async Task WaitForPhoneAsync(CancellationToken cancellationToken)
    {
        var changed = new SemaphoreSlim(0);
        void OnReachabilityChanged(object? sender, PhoneReachabilityChangedEventArgs args) => changed.Release();
        messaging.ReachabilityChanged += OnReachabilityChanged;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var isReachable = await messaging.IsPhoneReachableAsync();
                if (isReachable)
                {
                    return;
                }

                await changed.WaitAsync(CheckInterval, cancellationToken);
            }
        }
        finally
        {
            messaging.ReachabilityChanged -= OnReachabilityChanged;
        }
    }
}
