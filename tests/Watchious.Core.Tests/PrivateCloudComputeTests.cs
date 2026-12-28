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
        request.History.ShouldBe([new ModelTurn(true, "Where am I?"), new ModelTurn(false, "In Žilina.")]);
        request.Prompt.ShouldBe("And now?");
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
        ChatMessage picture = new(ChatRole.User, [new TextContent("What is this?"), new DataContent(new byte[] { 1 }, "image/png")]);
        ChatMessage result = new(ChatRole.Tool, [new FunctionResultContent("1", "80 %")]);
        var tools = new ChatOptions { Tools = [AIFunctionFactory.Create(() => "80 %", "get_battery")] };
        var json = new ChatOptions { ResponseFormat = ChatResponseFormat.Json };

        // Act
        Action askWithTools = () => chat.GetStreamingResponseAsync([hello], tools);
        Action askForJson = () => chat.GetStreamingResponseAsync([hello], json);
        Action askAboutPicture = () => chat.GetStreamingResponseAsync([picture]);
        Action askWithResult = () => chat.GetStreamingResponseAsync([hello, result]);

        // Assert
        askWithTools.ShouldThrow<NotSupportedException>().Message.ShouldContain("ChatOptions.Tools");
        askForJson.ShouldThrow<NotSupportedException>().Message.ShouldContain("ChatOptions.ResponseFormat");
        askAboutPicture.ShouldThrow<NotSupportedException>().Message.ShouldContain("DataContent");
        askWithResult.ShouldThrow<NotSupportedException>().Message.ShouldContain("tool");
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
            """{"instructions":"","history":[{"isUser":true,"text":"Hello"},{"isUser":false,"text":"Hi"}],"prompt":"Kôň?","seed":7}""");
    }

    [Fact]
    public void Messages_AreReadFromSwift()
    {
        // Act
        var text = AppleModelMessages.Read("""{"isRefused":false,"text":"Good"}""");
        var end = AppleModelMessages.Read("""{"isRefused":false,"usage":{"input":12,"cachedInput":4,"output":5,"reasoning":2}}""");
        var refusal = AppleModelMessages.Read("""{"isRefused":true}""");
        var failure = AppleModelMessages.Read("""{"isRefused":false,"error":"LimitReached","reason":"No more.","resetsAt":1800000000.5}""");

        // Assert
        text.Text.ShouldBe("Good");
        text.IsEnd.ShouldBeFalse();
        text.CreateException().ShouldBeNull();
        end.Usage.ShouldBe(Usage);
        end.IsEnd.ShouldBeTrue();
        refusal.IsRefused.ShouldBeTrue();
        refusal.IsEnd.ShouldBeTrue();
        failure.IsEnd.ShouldBeTrue();
        var exception = failure.CreateException().ShouldNotBeNull();
        exception.Error.ShouldBe(PrivateCloudComputeError.LimitReached);
        exception.Message.ShouldBe("No more.");
        exception.ResetsAt.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_500));
    }

    [Fact]
    public void ErrorNamesInSwift_AreThoseInCSharp()
    {
        // Arrange
        var swift = File.ReadAllText(Path.Combine(
            HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.FoundationModels", "watchOS", "FoundationModels.swift"));

        // Act
        var names = Regex.Matches(swift, "error: \"(\\w+)\"").Select(match => match.Groups[1].Value).ToList();

        // Assert: NotReady comes from the status.
        names.ShouldBe(Enum.GetNames<PrivateCloudComputeError>().Except([nameof(PrivateCloudComputeError.NotReady)]), ignoreOrder: true);
    }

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
