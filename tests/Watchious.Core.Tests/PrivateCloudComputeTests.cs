using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.FoundationModels;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PrivateCloudComputeTests
{
    private static readonly ModelUsage Usage = new(12, 4, 5, 2);

    private readonly FakeModelBackend _backend = new();
    private readonly IPrivateCloudCompute _cloud;

    public PrivateCloudComputeTests()
    {
        _cloud = new PrivateCloudCompute(_backend);
    }

    [Fact]
    public async Task Stream_GivesOnlyWhatIsNew()
    {
        // Arrange
        _backend.Answers = [new("Good"), new("Good"), new("Good morning"), new("Good morning") { Usage = Usage }];

        // Act
        var updates = await AskAsync();

        // Assert
        updates.Select(update => update.Text).ShouldBe(["Good", " morning", ""]);
        updates.Select(update => update.MessageId).Distinct().Count().ShouldBe(1);
        updates.Select(update => update.ResponseId).Distinct().Count().ShouldBe(1);
        updates.ShouldAllBe(update => update.Role == ChatRole.Assistant);
        updates.Select(update => update.FinishReason).ShouldBe([null, null, ChatFinishReason.Stop]);
    }

    [Fact]
    public async Task Stream_WhoseTextIsReplaced_StartsANewMessage()
    {
        // Arrange
        _backend.Answers = [new("Yes, of"), new("No."), new("No. Sorry.") { Usage = Usage }];

        // Act
        var response = (await AskAsync()).ToChatResponse();

        // Assert
        response.Messages.Select(message => message.Text).ShouldBe(["Yes, of", "No. Sorry."]);
    }

    [Fact]
    public async Task Response_HasTheTextAndTheUsage()
    {
        // Arrange
        _backend.Answers = [new("Good"), new("Good morning") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient();

        // Act
        var response = await chat.GetResponseAsync("Hello", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        response.Text.ShouldBe("Good morning");
        response.FinishReason.ShouldBe(ChatFinishReason.Stop);
        response.Usage.ShouldNotBeNull();
        response.Usage.InputTokenCount.ShouldBe(12);
        response.Usage.CachedInputTokenCount.ShouldBe(4);
        response.Usage.OutputTokenCount.ShouldBe(5);
        response.Usage.ReasoningTokenCount.ShouldBe(2);
        response.Usage.TotalTokenCount.ShouldBe(17);
    }

    [Fact]
    public async Task Response_WithATokenLimit_DoesNotSayWhyItEnded()
    {
        // Arrange
        _backend.Answers = [new("Good") { Usage = Usage }];

        // Act
        var updates = await AskAsync(new ChatOptions { MaxOutputTokens = 5 });

        // Assert
        updates.ShouldAllBe(update => update.FinishReason == null);
    }

    [Fact]
    public async Task RefusedAnswer_EndsWithTheContentFilter()
    {
        // Arrange
        _backend.Answers = [new("") { IsRefused = true }];

        // Act
        var response = (await AskAsync()).ToChatResponse();

        // Assert
        response.FinishReason.ShouldBe(ChatFinishReason.ContentFilter);
        response.Text.ShouldBeEmpty();
    }

    [Fact]
    public async Task Conversation_ReachesTheModel()
    {
        // Arrange
        ChatMessage[] messages =
        [
            new(ChatRole.System, "Be short."),
            new(ChatRole.User, "Where am I?"),
            new(ChatRole.Assistant, [new TextReasoningContent("Hm."), new TextContent("In Žilina."), new UsageContent()]),
            new(ChatRole.System, "Be kind."),
            new(ChatRole.User, "And now?"),
        ];
        var options = new ChatOptions
        {
            Instructions = "Answer in Slovak.",
            Temperature = 0.5f,
            MaxOutputTokens = 40,
            TopK = 3,
            TopP = 0.25f,
            Seed = -7,
            Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Medium },
        };
        using var chat = _cloud.CreateChatClient();

        // Act
        await chat.GetResponseAsync(messages, options, TestContext.Current.CancellationToken);

        // Assert
        var request = _backend.Request.ShouldNotBeNull();
        request.Instructions.ShouldBe("Be short.\nBe kind.\nAnswer in Slovak.");
        request.History.ShouldBe([new ModelTurn(ModelTurnKind.User, "Where am I?"), new ModelTurn(ModelTurnKind.Answer, "In Žilina.")]);
        request.Prompt.ShouldBe(new ModelTurn(ModelTurnKind.User, "And now?"));
        request.Temperature.ShouldBe(0.5);
        request.MaximumTokens.ShouldBe(40);
        request.TopK.ShouldBe(3);
        request.TopP.ShouldBe(0.25);
        request.Seed.ShouldBe(-7);
        request.Reasoning.ShouldBe("moderate");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(ReasoningEffort.None, null)]
    [InlineData(ReasoningEffort.Low, "light")]
    [InlineData(ReasoningEffort.High, "deep")]
    [InlineData(ReasoningEffort.ExtraHigh, "deep")]
    public void Reasoning_IsOneOfApplesLevels(ReasoningEffort? effort, string? level)
    {
        // Act
        var request = ModelRequest.Create([new(ChatRole.User, "Hello")], new ChatOptions { Reasoning = new ReasoningOptions { Effort = effort } });

        // Assert
        request.Reasoning.ShouldBe(level);
    }

    [Fact]
    public void WhatTheModelCanNotDoYet_Throws()
    {
        // Arrange
        using var chat = _cloud.CreateChatClient();
        ChatMessage hello = new(ChatRole.User, "Hello");
        ChatMessage sound = new(ChatRole.User, [new TextContent("What is this?"), new DataContent(new byte[] { 1 }, "audio/wav")]);
        ChatMessage address = new(ChatRole.User, [new UriContent("https://example.com/lake.png", "image/png")]);
        ChatMessage ownPicture = new(ChatRole.Assistant, [new DataContent(new byte[] { 1 }, "image/png")]);
        var tools = new ChatOptions { Tools = [new HostedWebSearchTool()] };
        var json = new ChatOptions { ResponseFormat = ChatResponseFormat.Json };

        // Act
        Action askWithToolsOfAServer = () => chat.GetStreamingResponseAsync([hello], tools);
        Action askForJson = () => chat.GetStreamingResponseAsync([hello], json);
        Action askAboutSound = () => chat.GetStreamingResponseAsync([sound]);
        Action askAboutAddress = () => chat.GetStreamingResponseAsync([address]);
        Action askAboutOwnPicture = () => chat.GetStreamingResponseAsync([ownPicture, hello]);
        Action askWithTextOfATool = () => chat.GetStreamingResponseAsync([hello, new ChatMessage(ChatRole.Tool, "80 %")]);

        // Assert
        askWithToolsOfAServer.ShouldThrow<NotSupportedException>().Message.ShouldContain("HostedWebSearchTool");
        askForJson.ShouldThrow<NotSupportedException>().Message.ShouldContain("ForJsonSchema");
        askAboutSound.ShouldThrow<NotSupportedException>().Message.ShouldContain("no audio/wav");
        askAboutAddress.ShouldThrow<NotSupportedException>().Message.ShouldContain("no UriContent");
        askAboutOwnPicture.ShouldThrow<NotSupportedException>().Message.ShouldContain("none of the role assistant");
        askWithTextOfATool.ShouldThrow<NotSupportedException>().Message.ShouldContain("tool");
    }

    [Fact]
    public void ConversationWithoutAQuestionAtItsEnd_Throws()
    {
        // Arrange
        using var chat = _cloud.CreateChatClient();

        // Act
        Action askNothing = () => chat.GetStreamingResponseAsync([new ChatMessage(ChatRole.System, "Be short.")]);
        Action askAfterAnswer = () => chat.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hello"), new ChatMessage(ChatRole.Assistant, "Hi")]);

        // Assert
        askNothing.ShouldThrow<ArgumentException>();
        askAfterAnswer.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public async Task Function_IsCalledAndItsResultGoesToTheModel()
    {
        // Arrange
        _backend.Answers =
        [
            new("Let me see."),
            new("Let me see.")
            {
                Usage = Usage,
                Calls = [new ModelCall("a1", "get_battery", """{"watch":"mine"}"""), new ModelCall("a2", "get_name", "{}")],
                Thoughts = [new ModelThought("Hm.", "c2ln"), new ModelThought("", null)],
            },
        ];
        _backend.AnswersAfterCalls = [new("80 %, "), new("80 %, Sam.") { Usage = Usage }];
        var asked = new List<string>();
        var getBattery = (string watch) =>
        {
            asked.Add(watch);
            return new BatteryAnswer(80);
        };
        using var chat = _cloud.CreateChatClient().AsBuilder().UseFunctionInvocation().Build();
        var options = new ChatOptions
        {
            Tools = [AIFunctionFactory.Create(getBattery, "get_battery", "How full it is."), AIFunctionFactory.Create(() => "Sam", "get_name")],
        };

        // Act
        var response = await chat.GetStreamingResponseAsync("Battery?", options, TestContext.Current.CancellationToken)
            .ToChatResponseAsync(TestContext.Current.CancellationToken);

        // Assert
        asked.ShouldBe(["mine"]);
        response.Messages[^1].Text.ShouldBe("80 %, Sam.");
        response.FinishReason.ShouldBe(ChatFinishReason.Stop);
        var request = _backend.Request.ShouldNotBeNull();
        request.Prompt.ShouldBeNull();
        request.Tools.ShouldNotBeNull().Select(tool => (tool.Name, tool.Description)).ShouldBe([("get_battery", "How full it is."), ("get_name", "")]);
        request.History.ShouldBe(
        [
            new ModelTurn(ModelTurnKind.User, "Battery?"),
            new ModelTurn(ModelTurnKind.Thought, "Hm.") { Signature = "c2ln" },
            new ModelTurn(ModelTurnKind.Thought, ""),
            new ModelTurn(ModelTurnKind.Answer, "Let me see."),
            new ModelTurn(ModelTurnKind.Call, """{"watch":"mine"}""") { CallId = "a1", Function = "get_battery" },
            new ModelTurn(ModelTurnKind.Call, "{}") { CallId = "a2", Function = "get_name" },
            new ModelTurn(ModelTurnKind.Result, """{"percent":80}""") { CallId = "a1", Function = "get_battery" },
            new ModelTurn(ModelTurnKind.Result, "Sam") { CallId = "a2", Function = "get_name" },
        ]);
    }

    [Fact]
    public async Task AnswerWithCalls_SaysThatItWaitsForThem()
    {
        // Arrange
        _backend.Answers = [new("") { Usage = Usage, Calls = [new ModelCall("a1", "get_weather", """{"city":"Žilina","days":3}""")] }];

        // Act
        var response = (await AskAsync()).ToChatResponse();

        // Assert
        response.FinishReason.ShouldBe(ChatFinishReason.ToolCalls);
        response.Usage.ShouldNotBeNull().TotalTokenCount.ShouldBe(17);
        var call = response.Messages.ShouldHaveSingleItem().Contents.OfType<FunctionCallContent>().ShouldHaveSingleItem();
        call.CallId.ShouldBe("a1");
        call.Name.ShouldBe("get_weather");
        call.Arguments.ShouldNotBeNull().Select(argument => $"{argument.Key}: {argument.Value}").ShouldBe(["city: Žilina", "days: 3"]);
    }

    [Fact]
    public void Pictures_KeepTheirPlaceBetweenTheTexts()
    {
        // Arrange
        ChatMessage earlier = new(ChatRole.User, [new DataContent(new byte[] { 1 }, "image/jpeg")]);
        ChatMessage question = new(ChatRole.User,
        [
            new TextContent("Is this"),
            new DataContent(new byte[] { 2, 3 }, "image/png") { Name = "lake" },
            new TextContent("the same?"),
        ]);

        // Act
        var request = ModelRequest.Create([earlier, new(ChatRole.Assistant, "A lake."), question], options: null);

        // Assert
        Describe(request.History[0]).ShouldBe(["picture 01"]);
        Describe(request.Prompt).ShouldBe(["Is this", "picture 0203 lake", "the same?"]);
        request.History[1].Contents.ShouldBeNull();
        AppleModelMessages.Write(request).ShouldContain("""{"text":"Is this"},{"picture":"AgM=","name":"lake"},{"text":"the same?"}""");
    }

    [Fact]
    public async Task Function_CanGiveThePictureThatTheModelAsksFor()
    {
        // Arrange
        _backend.Answers =
        [
            new("") { Usage = Usage, Calls = [new ModelCall("a1", "get_photo", "{}"), new ModelCall("a2", "get_map", "{}"), new ModelCall("a3", "get_place", "{}")] },
        ];
        _backend.AnswersAfterCalls = [new("A lake.") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient().AsBuilder().UseFunctionInvocation().Build();
        var options = new ChatOptions
        {
            Tools =
            [
                AIFunctionFactory.Create(() => new DataContent(new byte[] { 1 }, "image/jpeg"), "get_photo"),
                AIFunctionFactory.Create(GetMap, "get_map"),
                AIFunctionFactory.Create(() => new TextContent("Žilina"), "get_place"),
            ],
        };

        // Act
        await chat.GetResponseAsync("Where?", options, TestContext.Current.CancellationToken);

        // Assert
        var results = _backend.Request.ShouldNotBeNull().History.Where(turn => turn.Kind == ModelTurnKind.Result).ToList();
        results.Select(result => (result.CallId, result.Function)).ShouldBe([("a1", "get_photo"), ("a2", "get_map"), ("a3", "get_place")]);
        Describe(results[0]).ShouldBe(["picture 01"]);
        Describe(results[1]).ShouldBe(["The map:", "picture 02"]);
        results[2].ShouldBe(new ModelTurn(ModelTurnKind.Result, "Žilina") { CallId = "a3", Function = "get_place" });

        static IEnumerable<AIContent> GetMap()
        {
            return [new TextContent("The map:"), new DataContent(new byte[] { 2 }, "image/png")];
        }
    }

    [Fact]
    public void ResultThatTheModelCanNotRead_Throws()
    {
        // Arrange
        var call = new FunctionCallContent("a1", "get_photo");
        List<ChatMessage> messages =
        [
            new(ChatRole.User, "Where?"), new(ChatRole.Assistant, [call]),
            new(ChatRole.Tool, [new FunctionResultContent("a1", new UriContent("https://example.com/lake.png", "image/png"))]),
        ];

        // Act
        Action ask = () => ModelRequest.Create(messages, options: null);

        // Assert
        ask.ShouldThrow<NotSupportedException>().Message.ShouldContain("of a function, but no UriContent");
    }

    [Fact]
    public async Task Answer_IsTheObjectThatTheAppAsksFor()
    {
        // Arrange: Apple's framework gives the properties in any order.
        _backend.Answers = [new("""{"pets":[{"lives":7,"$type":"cat"},{"barks":true,"$type":"dog"}],"name":"Ľuboš"}""") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient();

        // Act
        var response = await chat.GetResponseAsync<Owner>("Who?", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        response.Result.Name.ShouldBe("Ľuboš");
        response.Result.Pets.ShouldBe([new Cat(7), new Dog(true)]);
        response.Text.ShouldBe("""{"pets":[{"$type":"cat","lives":7},{"$type":"dog","barks":true}],"name":"Ľuboš"}""");
        var schema = _backend.Request.ShouldNotBeNull().Answer.ShouldNotBeNull();
        schema.Root.Name.ShouldBe("Owner");
        schema.Root.Description.ShouldBe("Someone with pets.");
    }

    [Fact]
    public async Task Function_GetsAnObjectOfADerivedType()
    {
        // Arrange: Apple's framework gives the properties in any order.
        _backend.Answers = [new("") { Usage = Usage, Calls = [new ModelCall("a1", "feed", """{"times":2,"pet":{"lives":7,"$type":"cat"}}""")] }];
        _backend.AnswersAfterCalls = [new("Done.") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient().AsBuilder().UseFunctionInvocation().Build();
        var fed = new List<(Pet, int)>();
        var options = new ChatOptions { Tools = [AIFunctionFactory.Create((Pet pet, int times) => fed.Add((pet, times)), "feed")] };

        // Act
        await chat.GetResponseAsync("Feed the cat.", options, TestContext.Current.CancellationToken);

        // Assert
        fed.ShouldBe([(new Cat(7), 2)]);
    }

    [Fact]
    public async Task Object_CanNeedAFunctionFirst()
    {
        // Arrange
        _backend.Answers = [new("") { Usage = Usage, Calls = [new ModelCall("a1", "get_pets", "{}")] }];
        _backend.AnswersAfterCalls = [new("""{"name":"Sam","pets":[]}""") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient().AsBuilder().UseFunctionInvocation().Build();
        var options = new ChatOptions { Tools = [AIFunctionFactory.Create(() => 0, "get_pets")] };

        // Act
        var response = await chat.GetResponseAsync<Owner>("Who?", options, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        response.Result.Name.ShouldBe("Sam");
        _backend.Request.ShouldNotBeNull().Answer.ShouldNotBeNull();
    }

    [Fact]
    public async Task AnswerThatIsNoObject_IsInOne()
    {
        // Arrange
        _backend.Answers = [new("""{"data":[3,5]}""") { Usage = Usage }];
        using var chat = _cloud.CreateChatClient();

        // Act
        var response = await chat.GetResponseAsync<int[]>("How many?", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        response.Result.ShouldBe([3, 5]);
    }

    [Fact]
    public void SchemaOfTheAnswer_TakesTheNamesFromTheFormat()
    {
        // Arrange
        var schema = JsonDocument.Parse("""{"type":"object","properties":{"city":{"type":"object","additionalProperties":{"type":"string"}}}}""").RootElement;
        var empty = JsonDocument.Parse("""{"type":"object","properties":{}}""").RootElement;
        var withDescription = JsonDocument.Parse("""{"type":"object","description":"Its own.","properties":{}}""").RootElement;

        // Act
        var named = CreateRequest(ChatResponseFormat.ForJsonSchema(empty, "Trip", "Where to go."));
        var unnamed = CreateRequest(ChatResponseFormat.ForJsonSchema(empty));
        var described = CreateRequest(ChatResponseFormat.ForJsonSchema(withDescription));
        var text = CreateRequest(ChatResponseFormat.Text);
        Action wrong = () => CreateRequest(ChatResponseFormat.ForJsonSchema(schema));

        // Assert
        named.Answer.ShouldNotBeNull().Root.Name.ShouldBe("Trip");
        named.Answer.Root.Description.ShouldBe("Where to go.");
        unnamed.Answer.ShouldNotBeNull().Root.Name.ShouldBe("answer");
        described.Answer.ShouldNotBeNull().Root.Description.ShouldBe("Its own.");
        text.Answer.ShouldBeNull();
        wrong.ShouldThrow<NotSupportedException>().Message.ShouldContain("the JSON schema of the answer");

        static ModelRequest CreateRequest(ChatResponseFormat format)
        {
            return ModelRequest.Create([new(ChatRole.User, "Hello")], new ChatOptions { ResponseFormat = format });
        }
    }

    [Fact]
    public void ToolMode_IsOneOfApples()
    {
        // Arrange
        var battery = AIFunctionFactory.Create(() => 80, "get_battery");
        var name = AIFunctionFactory.Create(() => "Sam", "get_name");

        // Act
        var auto = CreateRequest(ChatToolMode.Auto);
        var none = CreateRequest(ChatToolMode.None);
        var any = CreateRequest(ChatToolMode.RequireAny);
        var one = CreateRequest(ChatToolMode.RequireSpecific("get_name"));
        Action other = () => CreateRequest(ChatToolMode.RequireSpecific("get_weather"));

        // Assert
        auto.ToolMode.ShouldBeNull();
        none.ToolMode.ShouldBe("disallowed");
        any.ToolMode.ShouldBe("required");
        any.Tools.ShouldNotBeNull().Count.ShouldBe(2);
        one.ToolMode.ShouldBe("required");
        one.Tools.ShouldNotBeNull().ShouldHaveSingleItem().Name.ShouldBe("get_name");
        other.ShouldThrow<ArgumentException>().Message.ShouldContain("get_weather");

        ModelRequest CreateRequest(ChatToolMode mode)
        {
            return ModelRequest.Create([new(ChatRole.User, "Hello")], new ChatOptions { Tools = [battery, name], ToolMode = mode });
        }
    }

    [Fact]
    public void ThoughtsOfAnotherModel_AreLeftOut()
    {
        // Arrange
        ChatMessage[] messages =
        [
            new(ChatRole.User, "Hello"),
            new(ChatRole.Assistant, [new TextReasoningContent("Hm.") { ProtectedData = "c2ln" }, new TextContent("Hi")]),
            new(ChatRole.User, "Hello again"),
        ];

        // Act
        var request = ModelRequest.Create(messages, null);

        // Assert
        request.History.Select(turn => turn.Kind).ShouldBe([ModelTurnKind.User, ModelTurnKind.Answer]);
    }

    [Fact]
    public void Result_BelongsToTheLastCallWithItsId()
    {
        // Arrange
        ChatMessage[] messages =
        [
            new(ChatRole.User, "Hello"),
            new(ChatRole.Assistant, [new FunctionCallContent("0", "get_battery")]),
            new(ChatRole.Tool, [new FunctionResultContent("0", 80)]),
            new(ChatRole.Assistant, [new FunctionCallContent("0", "vibrate")]),
            new(ChatRole.Tool, [new FunctionResultContent("0", null)]),
        ];

        // Act
        var request = ModelRequest.Create(messages, null);

        // Assert
        request.History[1].ShouldBe(new ModelTurn(ModelTurnKind.Call, "{}") { CallId = "0", Function = "get_battery" });
        request.History[2].ShouldBe(new ModelTurn(ModelTurnKind.Result, "80") { CallId = "0", Function = "get_battery" });
        request.History[4].ShouldBe(new ModelTurn(ModelTurnKind.Result, "") { CallId = "0", Function = "vibrate" });
    }

    [Fact]
    public void EmptyQuestion_IsStillTheQuestion()
    {
        // Act
        var request = ModelRequest.Create([new(ChatRole.User, "Hello"), new(ChatRole.Assistant, "Hi"), new(ChatRole.User, "")], null);

        // Assert
        request.Prompt.ShouldNotBeNull().Text.ShouldBeEmpty();
        request.History.Count.ShouldBe(2);
    }

    [Fact]
    public void ResultWithoutItsCall_Throws()
    {
        // Act
        Action create = () => ModelRequest.Create(
            [new(ChatRole.User, "Hello"), new(ChatRole.Tool, [new FunctionResultContent("a1", "80 %")])], null);

        // Assert
        create.ShouldThrow<ArgumentException>().Message.ShouldContain("a1");
    }

    [Theory]
    [InlineData(PrivateCloudComputeStatus.NotSupported)]
    [InlineData(PrivateCloudComputeStatus.DeviceNotEligible)]
    public async Task WatchWithoutTheModel_IsNotSupported(PrivateCloudComputeStatus status)
    {
        // Arrange
        _backend.Status = status;

        // Act
        var ask = () => AskAsync();
        Action getQuota = () => _cloud.GetQuota();
        Action showOptions = () => _cloud.ShowQuotaOptions();

        // Assert
        _cloud.IsAvailable.ShouldBeFalse();
        await ask.ShouldThrowAsync<FeatureNotSupportedException>();
        getQuota.ShouldThrow<FeatureNotSupportedException>();
        showOptions.ShouldThrow<FeatureNotSupportedException>();
        _backend.Request.ShouldBeNull();
        _backend.QuotaOptionsShown.ShouldBe(0);
    }

    [Fact]
    public async Task ModelThatIsNotReady_CanBeAskedLater()
    {
        // Arrange
        _backend.Status = PrivateCloudComputeStatus.NotReady;

        // Act
        var ask = () => AskAsync();
        var exception = await ask.ShouldThrowAsync<PrivateCloudComputeException>();
        _backend.Status = PrivateCloudComputeStatus.Available;
        await AskAsync();

        // Assert
        exception.Error.ShouldBe(PrivateCloudComputeError.NotReady);
        _backend.Request.ShouldNotBeNull();
    }

    [Fact]
    public async Task FailureInTheMiddle_ComesAfterTheTextBeforeIt()
    {
        // Arrange
        _backend.Answers = [new("Good")];
        _backend.Failure = new PrivateCloudComputeException(PrivateCloudComputeError.NoNetwork, "No network.");
        using var chat = _cloud.CreateChatClient();
        var text = "";

        // Act
        var ask = async () =>
        {
            await foreach (var update in chat.GetStreamingResponseAsync("Hello", cancellationToken: TestContext.Current.CancellationToken))
            {
                text += update.Text;
            }
        };

        // Assert
        var exception = await ask.ShouldThrowAsync<IOException>();
        exception.ShouldBeOfType<PrivateCloudComputeException>().Error.ShouldBe(PrivateCloudComputeError.NoNetwork);
        text.ShouldBe("Good");
    }

    [Fact]
    public void Quota_ComesFromTheWatch()
    {
        // Arrange
        _backend.Quota = new PrivateCloudComputeQuota { IsLimitReached = true, CanBeRaised = true };

        // Act
        var quota = _cloud.GetQuota();
        _cloud.ShowQuotaOptions();

        // Assert
        _cloud.IsAvailable.ShouldBeTrue();
        quota.ShouldBeSameAs(_backend.Quota);
        _backend.QuotaOptionsShown.ShouldBe(1);
    }

    [Fact]
    public void Client_TellsWhatItIs()
    {
        // Act
        using var chat = _cloud.CreateChatClient();

        // Assert
        chat.GetService<ChatClientMetadata>().ShouldNotBeNull().ProviderName.ShouldBe("apple.private_cloud_compute");
        chat.GetService<IChatClient>().ShouldBeSameAs(chat);
        chat.GetService<IPrivateCloudCompute>().ShouldBeNull();
        chat.GetService(typeof(IChatClient), "key").ShouldBeNull();
    }

    [Fact]
    public async Task EveryPlatformButAnAppleWatch_HasNoModel()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddPrivateCloudCompute();
        services.AddSingleton(provider => provider.GetRequiredService<IPrivateCloudCompute>().CreateChatClient());
        await using var provider = services.BuildServiceProvider();

        // Act
        var status = provider.GetRequiredService<IPrivateCloudCompute>().Status;
        var ask = () => provider.GetRequiredService<IChatClient>().GetResponseAsync("Hello", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        status.ShouldBe(PrivateCloudComputeStatus.NotSupported);
        await ask.ShouldThrowAsync<FeatureNotSupportedException>();
    }

    [Fact]
    public void Request_IsTheJsonThatSwiftReads()
    {
        // Arrange
        var request = ModelRequest.Create(
            [new(ChatRole.User, "Hello"), new(ChatRole.Assistant, "Hi"), new(ChatRole.User, "Kôň?")], new ChatOptions { Seed = 7 });

        // Act
        var json = AppleModelMessages.Write(request);

        // Assert
        Regex.Unescape(json).ShouldBe(
            """{"instructions":"","history":[{"kind":"User","text":"Hello"},{"kind":"Answer","text":"Hi"}],"prompt":{"kind":"User","text":"Kôň?"},"seed":7}""");
    }

    [Fact]
    public void RequestWithFunctions_IsTheJsonThatSwiftReads()
    {
        // Arrange
        var getBattery = AIFunctionFactory.Create((bool isExact) => 80, "get_battery", "How full it is.");
        ChatMessage[] messages =
        [
            new(ChatRole.User, "Battery?"),
            new(ChatRole.Assistant, [new FunctionCallContent("a1", "get_battery", new Dictionary<string, object?> { ["isExact"] = true })]),
            new(ChatRole.Tool, [new FunctionResultContent("a1", 80)]),
        ];

        // Act
        var json = AppleModelMessages.Write(ModelRequest.Create(messages, new ChatOptions { Tools = [getBattery], ToolMode = ChatToolMode.None }));

        // Assert
        Regex.Unescape(json).ShouldBe(
            """
            {"instructions":"","history":[{"kind":"User","text":"Battery?"},
            {"kind":"Call","text":"{"isExact":true}","callId":"a1","function":"get_battery"},
            {"kind":"Result","text":"80","callId":"a1","function":"get_battery"}],
            "tools":[{"name":"get_battery","description":"How full it is.","parameters":{"root":{"name":"get_battery","properties":[
            {"name":"isExact","part":{"type":"boolean"},"isOptional":false}]},"types":[]}}],"toolMode":"disallowed"}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public void Messages_AreReadFromSwift()
    {
        // Act
        var text = AppleModelMessages.Read("""{"isRefused":false,"text":"Good"}""");
        var end = AppleModelMessages.Read("""{"isRefused":false,"usage":{"input":12,"cachedInput":4,"output":5,"reasoning":2}}""");
        var calls = AppleModelMessages.Read(
            """
            {"isRefused":false,"calls":[{"id":"a1","function":"get_battery","arguments":"{}"}],"thoughts":[{"text":"Hm.","signature":"c2ln"},{"text":""}],
            "usage":{"input":12,"cachedInput":4,"output":5,"reasoning":2}}
            """);
        var refusal = AppleModelMessages.Read("""{"isRefused":true}""");
        var failure = AppleModelMessages.Read("""{"isRefused":false,"error":"LimitReached","reason":"No more.","resetsAt":1800000000.5}""");

        // Assert
        text.Text.ShouldBe("Good");
        text.IsEnd.ShouldBeFalse();
        text.CreateException().ShouldBeNull();
        end.Usage.ShouldBe(Usage);
        end.IsEnd.ShouldBeTrue();
        calls.IsEnd.ShouldBeTrue();
        calls.Calls.ShouldBe([new ModelCall("a1", "get_battery", "{}")]);
        calls.Thoughts.ShouldBe([new ModelThought("Hm.", "c2ln"), new ModelThought("", null)]);
        refusal.IsRefused.ShouldBeTrue();
        refusal.IsEnd.ShouldBeTrue();
        failure.IsEnd.ShouldBeTrue();
        var exception = failure.CreateException().ShouldNotBeNull();
        exception.Error.ShouldBe(PrivateCloudComputeError.LimitReached);
        exception.Message.ShouldBe("No more.");
        exception.ResetsAt.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_500));
    }

    [Fact]
    public void NamesInSwift_AreThoseInCSharp()
    {
        // Arrange
        var swift = File.ReadAllText(Path.Combine(
            HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.FoundationModels", "watchOS", "FoundationModels.swift"));

        // Act
        var names = Regex.Matches(swift, "error: \"(\\w+)\"").Select(match => match.Groups[1].Value).ToList();
        var turns = Regex.Matches(swift, "case \\w+ = \"(\\w+)\"").Select(match => match.Groups[1].Value).ToList();

        // Assert: NotReady comes from the status.
        names.ShouldBe(Enum.GetNames<PrivateCloudComputeError>().Except([nameof(PrivateCloudComputeError.NotReady)]), ignoreOrder: true);
        turns.ShouldBe(Enum.GetNames<ModelTurnKind>());
    }

    private static IEnumerable<string?> Describe(ModelTurn? turn)
    {
        return turn.ShouldNotBeNull().Contents.ShouldNotBeNull()
            .Select(content => content.Text ?? $"picture {Convert.ToHexString(content.Picture!.Value.Span)} {content.Name}".TrimEnd());
    }

    private sealed record BatteryAnswer(int Percent);

    [Description("Someone with pets.")]
    private sealed record Owner(string Name, Pet[] Pets);

    [JsonPolymorphic]
    [JsonDerivedType(typeof(Dog), "dog")]
    [JsonDerivedType(typeof(Cat), "cat")]
    private abstract record Pet;

    private sealed record Dog(bool Barks) : Pet;

    private sealed record Cat(int Lives) : Pet;

    private async Task<List<ChatResponseUpdate>> AskAsync(ChatOptions? options = null)
    {
        using var chat = _cloud.CreateChatClient();
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in chat.GetStreamingResponseAsync("Hello", options, TestContext.Current.CancellationToken))
        {
            updates.Add(update);
        }

        return updates;
    }
}
