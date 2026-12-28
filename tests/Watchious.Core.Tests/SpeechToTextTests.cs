using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Navigation;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// ISpeechToText in the preview, in live mode and in an app's tests, where a prompt stands in for the watch's voice input.
public class SpeechToTextTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Listen_ReturnsWhatIsTyped()
    {
        // Arrange
        await using var watch = await StartAsync();
        var listening = Speech(watch).ListenAsync("Your question", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.WaitForAsync("Your question", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<TextField>().EnterTextAsync("How far is the moon?");
        await watch.Find<Button>("OK").TapAsync();

        // Assert
        (await listening).ShouldBe("How far is the moon?");
    }

    [Theory]
    [InlineData("OK")]
    [InlineData("Cancel")]
    public async Task Listen_WithoutWords_ReturnsNull(string button)
    {
        // Arrange
        await using var watch = await StartAsync();
        var listening = Speech(watch).ListenAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.WaitForAsync("Say something", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>(button).TapAsync();

        // Assert
        (await listening).ShouldBeNull();
    }

    [Fact]
    public async Task Listen_ThatIsCancelled_ClosesItsPrompt()
    {
        // Arrange
        await using var watch = await StartAsync();
        var dialogs = watch.Services.GetRequiredService<DialogService>();
        using var cancellation = new CancellationTokenSource();
        var listening = Speech(watch).ListenAsync(cancellationToken: cancellation.Token);
        await watch.WaitForAsync("Say something", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await cancellation.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(listening.WaitAsync(Limit, TestContext.Current.CancellationToken));
        dialogs.Current.ShouldBeNull();
        // The page draws itself again a moment later.
        for (var i = 0; i < 100 && watch.FindAll<TextField>().Count > 0; i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        watch.FindAll<TextField>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Listen_ThatIsCancelledWhileItWaits_NeverAsks()
    {
        // Arrange
        await using var watch = await StartAsync();
        var dialogs = watch.Services.GetRequiredService<DialogService>();
        using var cancellation = new CancellationTokenSource();
        var first = Speech(watch).ListenAsync("First", cancellationToken: TestContext.Current.CancellationToken);
        var second = Speech(watch).ListenAsync("Second", cancellationToken: cancellation.Token);

        // Act
        await cancellation.CancelAsync();
        var shown = dialogs.Current?.Title;
        await watch.Find<Button>("Cancel").TapAsync();

        // Assert
        shown.ShouldBe("First");
        (await first).ShouldBeNull();
        await Should.ThrowAsync<OperationCanceledException>(second.WaitAsync(Limit, TestContext.Current.CancellationToken));
        dialogs.Current.ShouldBeNull();
    }

    [Fact]
    public async Task Listen_WithACancelledToken_DoesNotAsk()
    {
        // Arrange
        await using var watch = await StartAsync();
        var dialogs = watch.Services.GetRequiredService<DialogService>();
        var changes = 0;
        void OnChanged() => changes++;
        dialogs.Changed += OnChanged;

        // Act
        var listening = Speech(watch).ListenAsync(cancellationToken: new CancellationToken(canceled: true));

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(listening.WaitAsync(Limit, TestContext.Current.CancellationToken));
        dialogs.Changed -= OnChanged;
        changes.ShouldBe(0);
    }

    private static Task<TestWatch> StartAsync()
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp);
    }

    private static ISpeechToText Speech(TestWatch watch)
    {
        return watch.Services.GetRequiredService<ISpeechToText>();
    }
}
