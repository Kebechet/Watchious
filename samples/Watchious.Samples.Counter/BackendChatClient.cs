using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;
using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// Asks the app's own server, which has the model's key and chooses the model, its instructions and limits
// (samples/Watchious.Samples.AssistantServer). The ChatOptions stay on the watch: UseFunctionInvocation finds the tools there.
public sealed class BackendChatClient(HttpClient http, IOAuthSignIn signIn) : IChatClient
{
    private static readonly JsonTypeInfo<IEnumerable<ChatMessage>> Messages = GetTypeInfo<IEnumerable<ChatMessage>>();
    private static readonly JsonTypeInfo<ChatResponseUpdate> Update = GetTypeInfo<ChatResponseUpdate>();

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "chat");
        request.Content = new StringContent(JsonSerializer.Serialize(messages, Messages), Encoding.UTF8, "application/json");
        var tokens = await signIn.GetTokensAsync(cancellationToken);
        if (tokens is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        }

        // Without ResponseHeadersRead the whole answer would arrive at once.
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var updates = SseParser.Create(stream, (_, json) => JsonSerializer.Deserialize(json, Update)!);
        await foreach (var update in updates.EnumerateAsync(cancellationToken))
        {
            yield return update.Data;
        }
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
    }

    public void Dispose()
    {
        http.Dispose();
    }

    private static JsonTypeInfo<T> GetTypeInfo<T>()
    {
        return (JsonTypeInfo<T>)AIJsonUtilities.DefaultOptions.GetTypeInfo(typeof(T));
    }
}
