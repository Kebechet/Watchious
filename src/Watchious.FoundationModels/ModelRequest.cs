using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

// A question with the conversation before it. FoundationModels.swift reads it as JSON.
internal sealed record ModelRequest(string Instructions, IReadOnlyList<ModelTurn> History, string Prompt)
{
    public double? Temperature { get; init; }

    public int? MaximumTokens { get; init; }

    public int? TopK { get; init; }

    public double? TopP { get; init; }

    public long? Seed { get; init; }

    // "light", "moderate" or "deep".
    public string? Reasoning { get; init; }

    public static ModelRequest Create(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ThrowIfNotSupported(options);
        // The framework has one text of instructions, before everything else.
        var instructions = new List<string>();
        var turns = new List<ModelTurn>();
        foreach (var message in messages)
        {
            var text = ReadText(message);
            if (message.Role == ChatRole.System)
            {
                instructions.Add(text);
            }
            else
            {
                turns.Add(new ModelTurn(message.Role == ChatRole.User, text));
            }
        }

        if (turns.Count == 0 || !turns[^1].IsUser)
        {
            throw new ArgumentException("The last message has to be the user's.", nameof(messages));
        }

        if (!string.IsNullOrEmpty(options?.Instructions))
        {
            instructions.Add(options.Instructions);
        }

        return new ModelRequest(string.Join('\n', instructions), turns[..^1], turns[^1].Text)
        {
            Temperature = options?.Temperature,
            MaximumTokens = options?.MaxOutputTokens,
            TopK = options?.TopK,
            TopP = options?.TopP,
            Seed = options?.Seed,
            Reasoning = GetReasoning(options?.Reasoning?.Effort),
        };
    }

    private static void ThrowIfNotSupported(ChatOptions? options)
    {
        if (options?.Tools?.Count > 0)
        {
            throw new NotSupportedException("Private Cloud Compute can't call the app's functions yet. Leave ChatOptions.Tools empty.");
        }

        if (options?.ResponseFormat is ChatResponseFormatJson)
        {
            throw new NotSupportedException("Private Cloud Compute can't answer in JSON yet. Leave ChatOptions.ResponseFormat empty.");
        }
    }

    private static string ReadText(ChatMessage message)
    {
        if (message.Role != ChatRole.System && message.Role != ChatRole.User && message.Role != ChatRole.Assistant)
        {
            throw new NotSupportedException($"Private Cloud Compute can't read a message of the role {message.Role}.");
        }

        // An answer from before, of another model too, can also have its thoughts and its usage in it.
        var unknown = message.Contents.FirstOrDefault(content => content is not (TextContent or TextReasoningContent or UsageContent));
        if (unknown is not null)
        {
            throw new NotSupportedException($"Private Cloud Compute can only read text yet, and no {unknown.GetType().Name}.");
        }

        return message.Text;
    }

    private static string? GetReasoning(ReasoningEffort? effort)
    {
        return effort switch
        {
            ReasoningEffort.Low => "light",
            ReasoningEffort.Medium => "moderate",
            ReasoningEffort.High or ReasoningEffort.ExtraHigh => "deep",
            _ => null,
        };
    }
}

internal sealed record ModelTurn(bool IsUser, string Text);
