using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.AssistantServer;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The Counter sample's Assistant page and its server, the recipe of the README's "AI".
public class AssistantTests
{
    [Fact]
    public async Task Question_IsAnsweredByTheServer()
    {
        // Arrange
        await using var server = Assistant.Create("http://127.0.0.1:0", new ScriptedModel());
        await server.StartAsync(TestContext.Current.CancellationToken);
        await using var watch = await StartAsync(CreateClient(AddressOf(server)));

        // Act
        await watch.Find<TextField>().EnterTextAsync("How far is the moon?");
        await watch.WaitForAsync<Button>("Read aloud", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>(automationId: "answer").Text.ShouldStartWith("You asked: How far is the moon?");
    }

    [Fact]
    public async Task SpokenQuestion_IsAskedAtOnce()
    {
        // Arrange
        await using var server = Assistant.Create("http://127.0.0.1:0", new ScriptedModel());
        await server.StartAsync(TestContext.Current.CancellationToken);
        await using var watch = await StartAsync(CreateClient(AddressOf(server)));

        // Act
        await watch.Find<Button>("Speak").TapAsync();
        await watch.WaitForAsync("Your question", cancellationToken: TestContext.Current.CancellationToken);
        await watch.FindAll<TextField>().Last().EnterTextAsync("How far is the moon?");
        await watch.Find<Button>("OK").TapAsync();
        await watch.WaitForAsync<Button>("Read aloud", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>(automationId: "answer").Text.ShouldStartWith("You asked: How far is the moon?");
    }

    [Fact]
    public async Task Model_ReadsTheBatteryOnTheWatch()
    {
        // Arrange
        await using var server = Assistant.Create("http://127.0.0.1:0", new ScriptedModel());
        await server.StartAsync(TestContext.Current.CancellationToken);
        await using var watch = await StartAsync(CreateClient(AddressOf(server)), new TestDevice { BatteryPercent = 42 });

        // Act
        await watch.Find<TextField>().EnterTextAsync("Is my battery ok?");
        await watch.WaitForAsync<Button>("Read aloud", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>(automationId: "answer").Text.ShouldContain("42");
    }

    [Fact]
    public async Task Request_HasTheUsersToken()
    {
        // Arrange
        var network = new FakeNetwork();
        var chat = new BackendChatClient(new HttpClient(network) { BaseAddress = new Uri("https://example.com/") }, new SignedIn());

        // Act
        var answer = await chat.GetResponseAsync("Hi", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        answer.Text.ShouldBe("Hello");
        network.Authorizations.ShouldBe(["Bearer the token"]);
    }

    // As when watchOS stops the app in the middle of an answer.
    [Fact]
    public async Task AnswerThatBrokeOffWhileTheAppWasAway_IsAskedForAgain()
    {
        // Arrange
        var model = new BreakingModel();
        await using var watch = await StartAsync(model);
        await watch.Find<TextField>().EnterTextAsync("Hi");
        await watch.WaitForAsync<Label>("Hel", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        watch.Device.AppState = AppState.Background;
        model.BreakOff();
        await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);
        var questionsWhileAway = model.Questions.Count;
        watch.Device.AppState = AppState.Active;
        await watch.WaitForAsync<Button>("Read aloud", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        questionsWhileAway.ShouldBe(1);
        model.Questions.ShouldBe(["Hi", "Hi"]);
        watch.Find<Label>(automationId: "answer").Text.ShouldBe("Hello");
    }

    [Fact]
    public async Task AnswerThatBrokeOffInTheOpenApp_IsLeftToTheUser()
    {
        // Arrange
        var model = new BreakingModel();
        await using var watch = await StartAsync(model);
        await watch.Find<TextField>().EnterTextAsync("Hi");
        await watch.WaitForAsync<Label>("Hel", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        model.BreakOff();
        await watch.WaitForAsync<Label>("That didn't work. Try again.", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        model.Questions.ShouldBe(["Hi"]);
    }

    [Fact]
    public async Task ClosedPage_EndsTheRequest()
    {
        // Arrange
        var model = new BreakingModel();
        await using var watch = await StartAsync(model);
        await watch.Find<TextField>().EnterTextAsync("Hi");
        await watch.WaitForAsync<Label>("Hel", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.GoBackAsync();

        // Assert
        await model.Canceled.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        watch.Errors.ShouldBeEmpty();
    }

    private static Task<TestWatch> StartAsync(IChatClient chat, TestDevice? device = null)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = "/assistant",
            Device = device ?? new TestDevice(),
            ConfigureServices = services => services.AddChatClient(chat).UseFunctionInvocation(),
        });
    }

    private static BackendChatClient CreateClient(Uri address)
    {
        return new BackendChatClient(new HttpClient { BaseAddress = address }, new SignedIn());
    }

    private static Uri AddressOf(WebApplication server)
    {
        return new Uri(server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
    }

    private sealed class FakeNetwork : HttpMessageHandler
    {
        public List<string?> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorizations.Add(request.Headers.Authorization?.ToString());
            const string Answer = """
                data: {"role":"assistant","contents":[{"$type":"text","text":"Hel"}]}

                data: {"role":"assistant","contents":[{"$type":"text","text":"lo"}]}


                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Answer) });
        }
    }

    private sealed class SignedIn : IOAuthSignIn
    {
        public event EventHandler? SignedInChanged
        {
            add { }
            remove { }
        }

        public Task<OAuthTokens?> GetTokensAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<OAuthTokens?>(new OAuthTokens("the token"));
        }

        public Task<SignInResult> SignInWithBrowserAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<SignInCode> RequestCodeAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<SignInResult> WaitForUserAsync(SignInCode code, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task SignInAsync(OAuthTokens tokens) => throw new NotSupportedException();

        public Task SignOutAsync() => throw new NotSupportedException();
    }

    // Answers "Hel", and then "lo" from the second question on.
    private sealed class BreakingModel : IChatClient
    {
        private readonly TaskCompletionSource _brokenOff = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<string> Questions { get; } = [];

        public Task Canceled => _canceled.Task;

        public void BreakOff()
        {
            _brokenOff.SetResult();
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Questions.Add(messages.Single().Text);
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Hel");
            if (Questions.Count == 1)
            {
                try
                {
                    await _brokenOff.Task.WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    _canceled.SetResult();
                    throw;
                }

                throw new HttpRequestException("The connection was lost.");
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, "lo");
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
