using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using Watchious.FoundationModels;
using Xunit;

namespace Watchious.DeviceTests;

// Apple's framework with a model of the tests' own (FakeModel.swift). Apple's model needs Apple Intelligence and an entitlement.
public sealed partial class PrivateCloudComputeTests
{
    // 3 x 1 pixels.
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAMAAAABCAAAAAA+i0toAAAADElEQVR42mNgYGAAAAAEAAHI6uv5AAAAAElFTkSuQmCC";

    // 4 x 2 pixels, from a camera that was held upright: its Exif orientation is 6.
    private const string TurnedJpeg =
        "/9j/4AAQSkZJRgABAQAAAQABAAD/4QAiRXhpZgAATU0AKgAAAAgAAQESAAMAAAABAAYAAAAAAAD/2wBDABsSFBcUERsXFhceHBsgKEIrKCUlKFE6PTBCYFVlZF9VXVtqeJmB" +
        "anGQc1tdhbWGkJ6jq62rZ4C8ybqmx5moq6T/wAALCAACAAQBAREA/8QAFAABAAAAAAAAAAAAAAAAAAAAAP/EABQQAQAAAAAAAAAAAAAAAAAAAAD/2gAIAQEAAD8AP//Z";

    private readonly AppleModel _model = new(AskFakeModel);

    public void StatusCanBeRead()
    {
        // Act
        var status = _model.Status;
        Watch.Write($"Private Cloud Compute: {status}");

        // Assert
        Assert.NotEqual(PrivateCloudComputeStatus.NotSupported, status);
    }

    public async Task AnswerComesInParts()
    {
        // Act
        var answers = await AskAsync("count");

        // Assert: Apple's framework may put several parts of the model into one.
        Assert.StartsWith("one", answers[0].Text);
        Assert.NotEqual("one two three", answers[0].Text);
        Assert.Equal("one two three", answers[^1].Text);
        Assert.Equal(new ModelUsage(12, 4, 5, 2), answers[^1].Usage);
    }

    public async Task ConversationAndOptionsReachTheModel()
    {
        // Arrange
        var messages = new[]
        {
            new ChatMessage(ChatRole.System, "Be short."),
            new ChatMessage(ChatRole.User, "Kde som?"),
            new ChatMessage(ChatRole.Assistant, "V Žiline 🙂"),
            new ChatMessage(ChatRole.User, "describe"),
        };
        var options = new ChatOptions
        {
            Temperature = 0.5f,
            MaxOutputTokens = 40,
            TopK = 3,
            Seed = 7,
            Reasoning = new ReasoningOptions { Effort = ReasoningEffort.High },
        };

        // Act
        var answers = await AskAsync(ModelRequest.Create(messages, options));

        // Assert
        Assert.Equal(
            """
            instructions: Be short.
            prompt: Kde som?
            response: V Žiline 🙂
            prompt: describe
            temperature 0.5, 40 tokens, top 3 seed 7
            deep
            may call
            """.ReplaceLineEndings("\n"),
            answers[^1].Text);
    }

    public async Task FunctionsReachTheModel()
    {
        // Arrange
        var options = new ChatOptions { Tools = [CreateWeatherFunction()], ToolMode = ChatToolMode.RequireAny };

        // Act
        var answers = await AskAsync(ModelRequest.Create([new ChatMessage(ChatRole.User, "describe")], options));
        Watch.Write(answers[^1].Text);

        // Assert
        var tool = answers[^1].Text.Split('\n').Single(line => line.StartsWith("tool: ", StringComparison.Ordinal));
        Assert.StartsWith("tool: get_weather, The weather. {", tool);
        using var schema = JsonDocument.Parse(tool["tool: get_weather, The weather. ".Length..]);
        var properties = schema.RootElement.GetProperty("properties");
        Assert.Equal("The city.", properties.GetProperty("city").GetProperty("description").GetString());
        Assert.Equal(1, properties.GetProperty("days").GetProperty("minimum").GetInt32());
        Assert.Equal(5, properties.GetProperty("days").GetProperty("maximum").GetInt32());
        Assert.Equal("city days", string.Join(' ', schema.RootElement.GetProperty("required").EnumerateArray()));
        Assert.Contains("(default: Celsius)", tool);
        Assert.EndsWith("must call", answers[^1].Text);
    }

    public async Task CallsOfFunctionsEndTheAnswer()
    {
        // Act
        var answers = await AskAsync(ModelRequest.Create([new ChatMessage(ChatRole.User, "call")], CreateOptions()));

        // Assert
        var last = answers[^1];
        var calls = last.Calls ?? [];
        Assert.Equal("Let me see.", last.Text);
        Assert.Equal("a1 get_weather, a2 get_battery", string.Join(", ", calls.Select(call => $"{call.Id} {call.Function}")));
        Assert.Equal("Žilina", $"{calls[0].CreateContent().Arguments?["city"]}");
        Assert.Equal(new ModelThought("Hm.", Convert.ToBase64String("sig"u8)), last.Thoughts?.Single());
        Assert.Equal(new ModelUsage(20, 6, 7, 3), last.Usage);
    }

    public async Task CallBeforeATextIsFoundToo()
    {
        // Act
        var answers = await AskAsync(ModelRequest.Create([new ChatMessage(ChatRole.User, "call and talk")], CreateOptions()));

        // Assert
        Assert.Equal("One moment.", answers[^1].Text);
        Assert.Equal("get_battery", answers[^1].Calls?.Single().Function);
    }

    public async Task ModelGoesOnWithTheResults()
    {
        // Arrange
        var messages = new List<ChatMessage> { new(ChatRole.User, "call") };
        using var chat = new PrivateCloudComputeChatClient(new ReadyModel(_model)).AsBuilder().UseFunctionInvocation().Build();

        // Act
        var response = await chat.GetResponseAsync(messages, CreateOptions());

        // Assert: what the framework gives to a model after it called tools of Swift. The first line is for the
        // instructions, which also hold the tools. The framework gives the arguments in any order.
        var lines = response.Messages[^1].Text.Replace("""{"days": 2, "city": "Žilina"}""", """{"city": "Žilina", "days": 2}""").Split('\n');
        Assert.Equal(
            """
            prompt: call
            reasoning: Hm. signature sig
            response: Let me see.
            calls: a1 get_weather {"city": "Žilina", "days": 2}, a2 get_battery {}
            result: a1 get_weather sunny in Žilina
            result: a2 get_battery {"percent":80}
            """.ReplaceLineEndings("\n"),
            string.Join('\n', lines[1..7]));
    }

    public async Task PicturesReachTheModel()
    {
        // Arrange
        var png = new DataContent(Convert.FromBase64String(Png), "image/png") { Name = "map" };
        var turnedJpeg = new DataContent(Convert.FromBase64String(TurnedJpeg), "image/jpeg");
        var messages = new List<ChatMessage>
        {
            new(ChatRole.User, [new TextContent("Look: "), png]),
            new(ChatRole.Assistant, [new FunctionCallContent("a1", "get_photo")]),
            new(ChatRole.Tool, [new FunctionResultContent("a1", turnedJpeg)]),
            new(ChatRole.Assistant, "Nice."),
            new(ChatRole.User, [new TextContent("describe "), turnedJpeg, new TextContent(" and "), png]),
        };

        // Act
        var answers = await AskAsync(ModelRequest.Create(messages, options: null));
        Watch.Write(answers[^1].Text);

        // Assert
        Assert.StartsWith(
            """
            prompt: Look: [3x1, orientation 1, map]
            calls: a1 get_photo {}
            result: a1 get_photo [4x2, orientation 6, no name]
            response: Nice.
            prompt: describe [4x2, orientation 6, no name] and [3x1, orientation 1, map]
            """.ReplaceLineEndings("\n"),
            answers[^1].Text);
    }

    public async Task PictureThatTheWatchCanNotReadFails()
    {
        // Arrange
        var message = new ChatMessage(ChatRole.User, [new DataContent(new byte[] { 1, 2, 3 }, "image/png")]);

        // Act
        var exception = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => AskAsync(ModelRequest.Create([message], options: null)));

        // Assert
        Assert.Contains("can't read a picture", exception.Message);
    }

    public async Task AnswerIsAnObject()
    {
        // Arrange
        using var chat = new PrivateCloudComputeChatClient(new ReadyModel(_model));

        // Act
        var response = await chat.GetResponseAsync<Activity>("What next?", CreateJsonOptions());
        var run = (Run)response.Result;
        Watch.Write(run.Schema);

        // Assert
        Assert.Equal("Žilina", run.Name);
        Assert.Equal(30, run.Minutes);
        using var schema = JsonDocument.Parse(run.Schema);
        Assert.Equal("Activity", schema.RootElement.GetProperty("title").GetString());
        Assert.Contains("\"walk\"", run.Schema);
        Assert.Contains("From one to sixty.", run.Schema);
    }

    public async Task AnswerThatIsNoObjectFails()
    {
        // Arrange
        using var chat = new PrivateCloudComputeChatClient(new ReadyModel(_model));

        // Act
        var exception = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => chat.GetResponseAsync<Activity>("sorry", CreateJsonOptions()));

        // Assert: Apple's own message, without the answer.
        Assert.Equal(PrivateCloudComputeError.Unknown, exception.Error);
        Assert.Contains("content that cannot be completed", exception.Message);
    }

    public async Task ErrorsHaveTheirNames()
    {
        // Act
        var noNetwork = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => AskAsync("no network"));
        var limit = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => AskAsync("limit"));
        var tooLong = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => AskAsync("too long"));
        var unknown = await Assert.ThrowsAsync<PrivateCloudComputeException>(() => AskAsync("something else"));

        // Assert
        Assert.Equal(PrivateCloudComputeError.NoNetwork, noNetwork.Error);
        Assert.Equal("The tests have none.", noNetwork.Message);
        Assert.Equal(PrivateCloudComputeError.LimitReached, limit.Error);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000), limit.ResetsAt);
        Assert.Equal(PrivateCloudComputeError.ConversationTooLong, tooLong.Error);
        Assert.Equal(PrivateCloudComputeError.Unknown, unknown.Error);
    }

    public async Task RefusedAnswerSaysSo()
    {
        // Act
        var answers = await AskAsync("refuse");

        // Assert
        Assert.True(answers[^1].IsRefused);
    }

    public async Task CancellingStopsTheModel()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var answers = _model.AskAsync(CreateRequest("wait"), cancellation.Token).GetAsyncEnumerator();
        var firstAnswer = answers.MoveNextAsync().AsTask();
        await Eventually.IsTrueAsync(() => IsFakeModelWaiting() != 0);

        // Act
        await cancellation.CancelAsync();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstAnswer);
        await answers.DisposeAsync();
        await Eventually.IsTrueAsync(() => WasFakeModelCancelled() != 0);
    }

    private static ChatOptions CreateOptions()
    {
        return new ChatOptions { Tools = [CreateWeatherFunction(), AIFunctionFactory.Create(() => new Battery(80), "get_battery", serializerOptions: CreateJsonOptions())] };
    }

    private static AIFunction CreateWeatherFunction()
    {
        return AIFunctionFactory.Create(
            ([Description("The city.")] string city, [Range(1, 5)] int days, TemperatureUnit unit = TemperatureUnit.Celsius) => $"sunny in {city}",
            "get_weather",
            "The weather.",
            CreateJsonOptions());
    }

    // NativeAOT has no reflection for the JSON of the app's own types.
    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        options.TypeInfoResolverChain.Insert(0, FunctionsJson.Default);
        return options;
    }

    private Task<List<ModelAnswer>> AskAsync(string prompt)
    {
        return AskAsync(CreateRequest(prompt));
    }

    private async Task<List<ModelAnswer>> AskAsync(ModelRequest request)
    {
        var answers = new List<ModelAnswer>();
        await foreach (var answer in _model.AskAsync(request, CancellationToken.None))
        {
            answers.Add(answer);
        }

        return answers;
    }

    private static ModelRequest CreateRequest(string prompt)
    {
        return ModelRequest.Create([new ChatMessage(ChatRole.User, prompt)], null);
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_ask_model", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void AskFakeModel(string request, long question);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_is_model_waiting")]
    private static partial int IsFakeModelWaiting();

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_was_model_cancelled")]
    private static partial int WasFakeModelCancelled();

    // The simulator has no Apple Intelligence, so the client wouldn't ask.
    private sealed class ReadyModel(AppleModel model) : IModelBackend
    {
        public PrivateCloudComputeStatus Status => PrivateCloudComputeStatus.Available;

        public PrivateCloudComputeQuota GetQuota()
        {
            return model.GetQuota();
        }

        public void ShowQuotaOptions()
        {
            model.ShowQuotaOptions();
        }

        public IAsyncEnumerable<ModelAnswer> AskAsync(ModelRequest request, CancellationToken cancellationToken)
        {
            return model.AskAsync(request, cancellationToken);
        }
    }

    [JsonConverter(typeof(JsonStringEnumConverter<TemperatureUnit>))]
    internal enum TemperatureUnit
    {
        Celsius,
        Fahrenheit,
    }

    internal sealed record Battery(int Percent);

    [JsonPolymorphic]
    [JsonDerivedType(typeof(Run), "run")]
    [JsonDerivedType(typeof(Walk), "walk")]
    internal abstract record Activity;

    internal sealed record Run(string Name, [property: Description("From one to sixty.")] int Minutes, string Schema) : Activity;

    internal sealed record Walk(string Name) : Activity;

    [JsonSerializable(typeof(Activity))]
    [JsonSerializable(typeof(Battery))]
    [JsonSerializable(typeof(TemperatureUnit))]
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    internal sealed partial class FunctionsJson : JsonSerializerContext;
}
