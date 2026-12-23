using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Watchious.Essentials;

// Raises the events of the watch APIs. They come from the platform's own callbacks, where an exception from an app's
// handler would end the app, so each handler runs on its own: one that throws doesn't stop the others, and its exception
// goes to the app's error path (WatchiousAppBuilder). The handlers run where the platform called; a page updates itself
// through InvokeAsync.
public sealed class WatchEvents(Action<string, Exception> onHandlerFailed)
{
    private static readonly TimeSpan StopTime = TimeSpan.FromSeconds(2);

    public void Raise(EventHandler? handlers, object sender, [CallerArgumentExpression(nameof(handlers))] string eventName = "")
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            Run(() => handler(sender, EventArgs.Empty), sender, eventName);
        }
    }

    public void Raise<TEventArgs>(
        EventHandler<TEventArgs>? handlers,
        object sender,
        TEventArgs args,
        [CallerArgumentExpression(nameof(handlers))] string eventName = "")
    {
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            Run(() => handler(sender, args), sender, eventName);
        }
    }

    // For a handler that a package looks up and awaits.
    public async Task RunAsync(Func<Task> handler, string handlerName)
    {
        try
        {
            await handler();
        }
        catch (Exception exception)
        {
            onHandlerFailed(handlerName, exception);
        }
    }

    // For the handlers that an app registers for a package, such as IPushHandler, which may run when the watch started the app
    // only for them. Each gets the time until its token is cancelled, and then a moment to stop. Returns false when one threw
    // or didn't stop.
    public async Task<bool> RunHandlersAsync<THandler>(
        IServiceProvider services,
        TimeSpan time,
        string handlerName,
        Func<THandler, CancellationToken, Task> call)
        where THandler : class
    {
        try
        {
            return await Task.Run(() => RunEachAsync(services, time, handlerName, call)).WaitAsync(time + StopTime);
        }
        catch (TimeoutException exception)
        {
            onHandlerFailed(handlerName, exception);
            return false;
        }
    }

    // Has the scope, so that a handler that nobody waits for any more keeps its services.
    private async Task<bool> RunEachAsync<THandler>(
        IServiceProvider services,
        TimeSpan time,
        string handlerName,
        Func<THandler, CancellationToken, Task> call)
        where THandler : class
    {
        using var cancellation = new CancellationTokenSource(time);
        await using var scope = services.CreateAsyncScope();
        var haveAllRun = true;
        foreach (var handler in scope.ServiceProvider.GetServices<THandler>())
        {
            try
            {
                await call(handler, cancellation.Token);
            }
            catch (Exception exception)
            {
                haveAllRun = false;
                onHandlerFailed(handlerName, exception);
            }
        }

        return haveAllRun;
    }

    // For what a package does on its own, with no caller to throw to.
    public void ReportFailure(string name, Exception exception)
    {
        onHandlerFailed(name, exception);
    }

    private void Run(Action handler, object sender, string eventName)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new GuardedContext(previous, exception => Report(sender, eventName, exception)));
        try
        {
            handler();
        }
        catch (Exception exception)
        {
            Report(sender, eventName, exception);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private void Report(object sender, string eventName, Exception exception)
    {
        onHandlerFailed($"{sender.GetType().Name}.{eventName}", exception);
    }

    // An async handler (async void) that throws after an await posts its exception to the context it started in, which
    // rethrows it: with none, on the thread pool, and that ends the app too. This one runs what it is given where the
    // handler would have run it, and reports the exception.
    private sealed class GuardedContext(SynchronizationContext? inner, Action<Exception> report) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state)
        {
            if (inner is null)
            {
                ThreadPool.QueueUserWorkItem(_ => Run(callback, state));
            }
            else
            {
                inner.Post(_ => Run(callback, state), null);
            }
        }

        public override void Send(SendOrPostCallback callback, object? state)
        {
            if (inner is null)
            {
                callback(state);
            }
            else
            {
                inner.Send(callback, state);
            }
        }

        public override SynchronizationContext CreateCopy()
        {
            return this;
        }

        private void Run(SendOrPostCallback callback, object? state)
        {
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                callback(state);
            }
            catch (Exception exception)
            {
                report(exception);
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }
}
