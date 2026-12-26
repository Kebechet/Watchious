using System.Reflection.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Watchious.Preview;

[assembly: MetadataUpdateHandler(typeof(RunningCode))]

namespace Watchious.Preview;

// Which code the app runs, for a page whose app stopped (running-code.js): dotnet watch starts the app again for a change that Hot
// Reload can't apply, and an app that failed to start may do so after one that it can.
internal static class RunningCode
{
    private static readonly string Process = Guid.NewGuid().ToString("N");
    private static readonly TaskCompletionSource PageAsked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static int _changes;

    private static string Id => $"{Process}-{Volatile.Read(ref _changes)}";

    // From 2 on, dotnet watch may have ended an earlier run: it also counts the builds that failed.
    // https://learn.microsoft.com/dotnet/core/tools/dotnet-watch#environment-variables
    private static bool IsRestart => int.TryParse(Environment.GetEnvironmentVariable("DOTNET_WATCH_ITERATION"), out var iteration) && iteration > 1;

    public static void MapRunningCode(this IEndpointRouteBuilder web)
    {
        web.MapPageResources("running-code.js");
        web.MapGet("/running-code", () =>
        {
            PageAsked.TrySetResult();
            return Results.Text(Id);
        });
    }

    // Whether a page still waits for the app since the run before this one: it then asks at least once a second, also in a
    // tab that isn't shown.
    public static async Task<bool> IsPageOpenAsync(CancellationToken cancellationToken)
    {
        if (!IsRestart)
        {
            return false;
        }

        var first = await Task.WhenAny(PageAsked.Task, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
        return first == PageAsked.Task;
    }

    internal static void UpdateApplication(Type[]? updatedTypes)
    {
        Interlocked.Increment(ref _changes);
    }
}
