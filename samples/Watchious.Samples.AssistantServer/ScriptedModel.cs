using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Watchious.Samples.AssistantServer;

// Stands in for a model, so that the sample needs no account. It answers word by word, and asks the watch for its battery level when the
// question is about it.
public sealed class ScriptedModel : IChatClient
{
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var last = messages.Last();
        var battery = last.Contents.OfType<FunctionResultContent>().FirstOrDefault();
        if (battery is null && last.Text.Contains("battery", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("1", "get_battery")]);
            yield break;
        }

        var answer = battery is null
            ? $"You asked: {last.Text} A real model would answer here, and its words would arrive one by one like these."
            : $"Your watch's battery is at {battery.Result}.";
        foreach (var word in answer.Split(' '))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(120), cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, $"{word} ");
        }
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
