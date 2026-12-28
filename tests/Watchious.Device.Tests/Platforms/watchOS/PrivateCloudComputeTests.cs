using System.Runtime.InteropServices;
using Microsoft.Extensions.AI;
using Watchious.FoundationModels;
using Xunit;

namespace Watchious.DeviceTests;

// Apple's framework with a model of the tests' own (FakeModel.swift). Apple's model needs Apple Intelligence and an entitlement.
public sealed partial class PrivateCloudComputeTests
{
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
            """.ReplaceLineEndings("\n"),
            answers[^1].Text);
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
}
