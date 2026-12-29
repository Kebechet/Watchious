using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

internal sealed class PrivateCloudComputeChatClient(IModelBackend backend) : IChatClient
{
    private static readonly ChatClientMetadata Metadata = new("apple.private_cloud_compute");

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        return AnswerAsync(ModelRequest.Create(messages, options), cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        if (serviceKey is not null)
        {
            return null;
        }

        return serviceType == typeof(ChatClientMetadata) ? Metadata : serviceType.IsInstanceOfType(this) ? this : null;
    }

    public void Dispose()
    {
    }

    private async IAsyncEnumerable<ChatResponseUpdate> AnswerAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var status = backend.Status;
        PrivateCloudCompute.ThrowIfNotSupported(status);
        if (status == PrivateCloudComputeStatus.NotReady)
        {
            throw new PrivateCloudComputeException(PrivateCloudComputeError.NotReady, "Private Cloud Compute isn't ready on this watch.");
        }

        var responseId = CreateId();
        var messageId = CreateId();
        var sent = "";
        var sorter = request.Answer is null ? null : new ModelJsonSorter(request.Answer);
        await foreach (var unsorted in backend.AskAsync(request, cancellationToken))
        {
            var answer = sorter is null || unsorted.Text.Length == 0 ? unsorted : unsorted with { Text = sorter.Sort(unsorted.Text) };

            // The framework lets a model replace what it has said. An update can only add, so the new text is a message of its own.
            if (!answer.Text.StartsWith(sent, StringComparison.Ordinal))
            {
                messageId = CreateId();
                sent = "";
            }

            var contents = new List<AIContent>();
            if (answer.Text.Length > sent.Length)
            {
                contents.Add(new TextContent(answer.Text[sent.Length..]));
                sent = answer.Text;
            }

            contents.AddRange(answer.Thoughts?.Select(thought => thought.CreateContent()) ?? []);
            contents.AddRange(answer.Calls?.Select(call => Sort(call, request).CreateContent()) ?? []);
            if (answer.Usage is not null)
            {
                contents.Add(new UsageContent(ReadUsage(answer.Usage)));
            }

            var finishReason = GetFinishReason(answer, request);
            if (contents.Count > 0 || finishReason is not null)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, contents)
                {
                    ResponseId = responseId,
                    MessageId = messageId,
                    FinishReason = finishReason,
                };
            }
        }
    }

    private static ModelCall Sort(ModelCall call, ModelRequest request)
    {
        var function = request.Tools?.FirstOrDefault(tool => tool.Name == call.Function);
        return function is null ? call : call with { Arguments = new ModelJsonSorter(function.Parameters).Sort(call.Arguments) };
    }

    private static ChatFinishReason? GetFinishReason(ModelAnswer answer, ModelRequest request)
    {
        if (answer.IsRefused)
        {
            return ChatFinishReason.ContentFilter;
        }

        if (answer.Calls is not null)
        {
            return ChatFinishReason.ToolCalls;
        }

        // The framework doesn't tell whether the answer ended by itself or at the limit.
        return answer.Usage is not null && request.MaximumTokens is null ? ChatFinishReason.Stop : null;
    }

    private static UsageDetails ReadUsage(ModelUsage usage)
    {
        return new UsageDetails
        {
            InputTokenCount = usage.Input,
            CachedInputTokenCount = usage.CachedInput,
            OutputTokenCount = usage.Output,
            ReasoningTokenCount = usage.Reasoning,
            TotalTokenCount = usage.Input + usage.Output,
        };
    }

    private static string CreateId()
    {
        return Guid.NewGuid().ToString("N");
    }
}
