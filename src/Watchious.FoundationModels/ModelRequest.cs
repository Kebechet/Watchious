using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

// A question with the conversation before it. Without a prompt, the model goes on from the results of functions at the end of the history.
// FoundationModels.swift reads it as JSON.
internal sealed record ModelRequest(string Instructions, IReadOnlyList<ModelTurn> History, ModelTurn? Prompt)
{
    public IReadOnlyList<ModelTool>? Tools { get; init; }

    // The answer is JSON of this schema.
    public ModelSchema? Answer { get; init; }

    // "required" or "disallowed". Otherwise the model decides whether it calls a function.
    public string? ToolMode { get; init; }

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
        // The framework has one text of instructions, before everything else.
        var instructions = new List<string>();
        var turns = new List<ModelTurn>();
        foreach (var message in messages)
        {
            if (message.Role == ChatRole.System)
            {
                instructions.Add(message.Text);
            }
            else
            {
                ReadTurns(message, turns);
            }
        }

        if (!string.IsNullOrEmpty(options?.Instructions))
        {
            instructions.Add(options.Instructions);
        }

        var last = turns.LastOrDefault();
        var hasPrompt = last?.Kind == ModelTurnKind.User;
        if (!hasPrompt && last?.Kind != ModelTurnKind.Result)
        {
            throw new ArgumentException("The last message has to be the user's, or the results of functions.", nameof(messages));
        }

        return new ModelRequest(string.Join('\n', instructions), hasPrompt ? turns[..^1] : turns, hasPrompt ? last : null)
        {
            Tools = ReadTools(options),
            Answer = ReadAnswer(options),
            ToolMode = GetToolMode(options),
            Temperature = options?.Temperature,
            MaximumTokens = options?.MaxOutputTokens,
            TopK = options?.TopK,
            TopP = options?.TopP,
            Seed = options?.Seed,
            Reasoning = GetReasoning(options?.Reasoning?.Effort),
        };
    }

    private static void ReadTurns(ChatMessage message, List<ModelTurn> turns)
    {
        var unknown = message.Contents.FirstOrDefault(content =>
            content is not (TextContent or DataContent or TextReasoningContent or UsageContent or FunctionCallContent or FunctionResultContent));
        if (unknown is not null)
        {
            throw new NotSupportedException($"Private Cloud Compute can read texts and pictures, but no {unknown.GetType().Name}.");
        }

        var contents = ModelContent.ReadPictures(message.Contents);
        if (contents is not null && message.Role != ChatRole.User)
        {
            throw new NotSupportedException($"Private Cloud Compute can read pictures of the user and of functions, but none of the role {message.Role}.");
        }

        // In the order of the framework: the model thinks, answers, and then calls functions.
        turns.AddRange(message.Contents.OfType<TextReasoningContent>().Select(ModelThought.Read).OfType<ModelThought>()
            .Select(thought => new ModelTurn(ModelTurnKind.Thought, thought.Text) { Signature = thought.Signature }));
        if (message.Role == ChatRole.User || message.Text.Length > 0)
        {
            turns.Add(new ModelTurn(GetKind(message.Role), message.Text) { Contents = contents });
        }

        turns.AddRange(message.Contents.OfType<FunctionCallContent>().Select(call =>
            new ModelTurn(ModelTurnKind.Call, ModelCall.WriteArguments(call.Arguments)) { CallId = call.CallId, Function = call.Name }));
        foreach (var result in message.Contents.OfType<FunctionResultContent>())
        {
            var call = turns.FindLast(turn => turn.CallId == result.CallId)
                ?? throw new ArgumentException($"The function's result '{result.CallId}' has no call before it.", nameof(message));
            turns.Add(ReadResult(result.Result) with { CallId = call.CallId, Function = call.Function });
        }
    }

    // Microsoft.Extensions.AI leaves the AIContent of a function as it is, and makes JSON of everything else.
    private static ModelTurn ReadResult(object? result)
    {
        var contents = result is AIContent ? [(AIContent)result] : result as IEnumerable<AIContent>;
        if (contents is null)
        {
            return new ModelTurn(ModelTurnKind.Result, ModelCall.WriteResult(result));
        }

        var unknown = contents.FirstOrDefault(content => content is not (TextContent or DataContent));
        return unknown is null
            ? new ModelTurn(ModelTurnKind.Result, string.Concat(contents.OfType<TextContent>())) { Contents = ModelContent.ReadPictures(contents) }
            : throw new NotSupportedException($"Private Cloud Compute can read texts and pictures of a function, but no {unknown.GetType().Name}.");
    }

    private static ModelTurnKind GetKind(ChatRole role)
    {
        return role == ChatRole.User ? ModelTurnKind.User
            : role == ChatRole.Assistant ? ModelTurnKind.Answer
            : throw new NotSupportedException($"Private Cloud Compute can't read a text of the role {role}.");
    }

    private static List<ModelTool>? ReadTools(ChatOptions? options)
    {
        if (options?.Tools is null || options.Tools.Count == 0)
        {
            return null;
        }

        var other = options.Tools.FirstOrDefault(tool => tool is not AIFunctionDeclaration);
        if (other is not null)
        {
            throw new NotSupportedException($"Private Cloud Compute only calls functions of the app, and has no {other.GetType().Name}.");
        }

        // The framework can only require any function, so the model gets just the one.
        var required = (options.ToolMode as RequiredChatToolMode)?.RequiredFunctionName;
        var functions = options.Tools.Cast<AIFunctionDeclaration>().Where(function => required is null || function.Name == required).ToList();
        if (functions.Count == 0)
        {
            throw new ArgumentException($"ChatOptions.ToolMode requires the function {required}, which isn't in ChatOptions.Tools.", nameof(options));
        }

        return functions.ConvertAll(function =>
            new ModelTool(function.Name, function.Description, ModelSchemaReader.Read(function.JsonSchema, function.Name, $"the function {function.Name}")));
    }

    private static ModelSchema? ReadAnswer(ChatOptions? options)
    {
        if (options?.ResponseFormat is not ChatResponseFormatJson)
        {
            return null;
        }

        var format = (ChatResponseFormatJson)options.ResponseFormat;
        if (format.Schema is null)
        {
            throw new NotSupportedException(
                "Private Cloud Compute answers in JSON only by a schema. Use GetResponseAsync<T>, or ChatResponseFormat.ForJsonSchema.");
        }

        var schema = ModelSchemaReader.Read(format.Schema.Value, format.SchemaName ?? "answer", "the answer");
        return schema with { Root = schema.Root with { Description = schema.Root.Description ?? format.SchemaDescription } };
    }

    private static string? GetToolMode(ChatOptions? options)
    {
        return options?.ToolMode switch
        {
            RequiredChatToolMode => "required",
            NoneChatToolMode => "disallowed",
            _ => null,
        };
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

// The names are in FoundationModels.swift too.
internal enum ModelTurnKind
{
    User,
    Answer,
    Thought,
    Call,
    Result,
}

// The text of a call is its arguments as JSON.
internal sealed record ModelTurn(ModelTurnKind Kind, string Text)
{
    // Instead of the text, when the user or a function gives pictures too.
    public IReadOnlyList<ModelContent>? Contents { get; init; }

    // Of a call and its result.
    public string? CallId { get; init; }

    // Of a call and its result.
    public string? Function { get; init; }

    // Of a thought.
    public string? Signature { get; init; }
}

internal sealed record ModelTool(string Name, string Description, ModelSchema Parameters);
