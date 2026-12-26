using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Shouldly;
using Watchious.Controls;
using Watchious.Samples.AssistantServer;
using Xunit;

namespace Watchious.EndToEnd.Tests;

// On a watch, this is also the platform's own HTTP client, and on an Apple Watch the JSON of Microsoft.Extensions.AI under NativeAOT.
public class AssistantTests
{
    [Fact]
    public async Task Answer_IsShownWhileItArrives()
    {
        // Arrange
        var model = new HalvesModel();
        await using var server = Assistant.Create($"http://localhost:{CounterWatch.AssistantPort}", model);
        await server.StartAsync(TestContext.Current.CancellationToken);
        await using var watch = await CounterWatch.StartAsync("/assistant");

        // Act
        await watch.Find<TextField>(automationId: "question").EnterTextAsync("Is my battery ok?");
        await watch.WaitForAsync<Label>("The battery", cancellationToken: TestContext.Current.CancellationToken);
        model.SendSecondHalf();
        await watch.WaitForAsync<Button>("Read aloud", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>(automationId: "answer").Text.ShouldBe("The battery is fine.");
        model.Battery.ShouldNotBeNullOrEmpty();
    }

    // Asks the watch for its battery level, and then answers in two halves.
    private sealed class HalvesModel : IChatClient
    {
        private readonly TaskCompletionSource _isFirstHalfShown = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string? Battery { get; private set; }

        public void SendSecondHalf()
        {
            _isFirstHalfShown.SetResult();
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var battery = messages.Last().Contents.OfType<FunctionResultContent>().FirstOrDefault();
            if (battery is null)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("1", "get_battery")]);
                yield break;
            }

            Battery = battery.Result?.ToString();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "The battery");
            await _isFirstHalfShown.Task.WaitAsync(cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, " is fine.");
        }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
