using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Watchious.DeviceTests;

public enum TestOutcome
{
    Passed,
    Skipped,
    Failed,
}

public sealed record TestResult(string Name, TestOutcome Outcome, string? Message, TimeSpan Time);

// xUnit's own runners need a console or a test host, which an app on a watch isn't, so only its Assert is used here. As in
// xUnit, each test gets an instance of its class of its own, with the app's services in its constructor. Every public method that
// the class declares is a test, other than Dispose and DisposeAsync.
public sealed class DeviceTestRunner(IServiceProvider services)
{
    // Assert.Skip's messages start with it.
    private const string SkipToken = "$XunitDynamicSkip$";

    private static readonly TimeSpan TestTime = TimeSpan.FromMinutes(2);

    private readonly List<(string Name, Func<Task> Run)> _tests = [];

    public int Count => _tests.Count;

    public DeviceTestRunner Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.PublicConstructors)] TTests>()
        where TTests : class
    {
        foreach (var method in typeof(TTests).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (method.Name is not (nameof(IDisposable.Dispose) or nameof(IAsyncDisposable.DisposeAsync)))
            {
                _tests.Add(($"{typeof(TTests).Name}.{method.Name}", () => RunAsync(() => ActivatorUtilities.CreateInstance<TTests>(services), method)));
            }
        }

        return this;
    }

    public async Task<IReadOnlyList<TestResult>> RunAsync(Func<TestResult, Task> onResult)
    {
        var results = new List<TestResult>();
        foreach (var (name, run) in _tests)
        {
            var started = Stopwatch.GetTimestamp();
            var (outcome, message) = await RunAsync(run);
            var result = new TestResult(name, outcome, message, Stopwatch.GetElapsedTime(started));
            results.Add(result);
            await onResult(result);
        }

        return results;
    }

    private static async Task<(TestOutcome Outcome, string? Message)> RunAsync(Func<Task> run)
    {
        try
        {
            await Task.Run(run).WaitAsync(TestTime);
            return (TestOutcome.Passed, null);
        }
        catch (SkipException exception)
        {
            return (TestOutcome.Skipped, exception.Message.Replace(SkipToken, ""));
        }
        catch (Exception exception)
        {
            return (TestOutcome.Failed, exception.ToString());
        }
    }

    private static async Task RunAsync(Func<object> create, MethodInfo method)
    {
        var tests = create();
        try
        {
            var result = method.Invoke(tests, BindingFlags.DoNotWrapExceptions, null, null, null);
            if (result is Task task)
            {
                await task;
            }
        }
        finally
        {
            if (tests is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }

            (tests as IDisposable)?.Dispose();
        }
    }
}
