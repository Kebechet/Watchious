# AI in a watch app

A watch app talks to an AI model like any .NET app: through `IChatClient` of
[Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai). The answer appears word by word while it arrives, and the
model can use functions of the watch. Device > Assistant in the Counter sample does all of this, against a small server that needs no account:

```bash
dotnet run --project samples/Watchious.Samples.AssistantServer
dotnet run -f net10.0 --project samples/Watchious.Samples.Counter.App      # the preview: open Device > Assistant
```

## The app asks your server, and your server asks the model

🛑 **The key of an AI provider doesn't belong in the app.** Anyone can read it out of the app's package and use it at your expense. A server of
your own has the key. It also has the model's name, its instructions and its limits, which you can then change without a new version of the app.

**The server** passes the answer on as it comes, as server-sent events:

```csharp
builder.Services.AddChatClient(…);     // the client of your provider, with its key

app.MapPost("/chat", (List<ChatMessage> messages, IChatClient model, CancellationToken cancellationToken) =>
    TypedResults.ServerSentEvents(model.GetStreamingResponseAsync(messages, options, cancellationToken)))
    .RequireAuthorization();
```

⚠️ `RequireAuthorization` matters as much as the hidden key: a server that answers everybody is as open as a key in the app. The user's token
comes from [`IOAuthSignIn`](../README.md#signing-in).

**The app** has an `IChatClient` that asks this server,
[BackendChatClient.cs](../samples/Watchious.Samples.Counter/BackendChatClient.cs), to copy into your app:

```csharp
builder.Services
    .AddChatClient(services => new BackendChatClient(
        new HttpClient { BaseAddress = new Uri("https://api.example.com/") }, services.GetRequiredService<IOAuthSignIn>()))
    .UseFunctionInvocation();
```

**The page** gets it with `@inject IChatClient Chat`:

```razor
<TextField Placeholder="Question" @bind-Text="question" UseSystemInput="true" Completed="AskAsync" />
<Label>@answer</Label>

@code {
    private async Task AskAsync()
    {
        answer = "";
        await foreach (var update in Chat.GetStreamingResponseAsync(question, cancellationToken: closed.Token))
        {
            answer += update.Text;
            StateHasChanged();
        }
    }
}
```

## What is different on a watch

- **The wrist goes down before the answer is there.** watchOS then stops the app, and the connection ends with an `HttpRequestException` or an
  `IOException`. [AssistantPage.razor](../samples/Watchious.Samples.Counter/AssistantPage.razor) asks again once the user is back
  (`IAppLifecycle`).
- **Short answers.** Ask for one or two sentences without Markdown in the server's `ChatOptions.Instructions`, as a `Label` shows the `**` too.
  `MaxOutputTokens` only limits the cost: an answer that is too long ends in the middle.
- **Questions are spoken.** `UseSystemInput` opens the watch's own input with dictation at once. For a button that listens, without a text
  field, there is `ISpeechToText.ListenAsync()`.
- **Answers can be, too.** `ITextToSpeech.SpeakAsync(answer)` reads one aloud. A Wear OS watch without a voice throws
  `FeatureNotSupportedException`.
- ⚠️ **Plain http is only for trying it out.** Release builds need https. The Debug build for an Apple Watch or the simulator may use plain http
  in the local network. Android refuses it in every build, unless the app allows it:

  ```csharp
  #if DEBUG
  [assembly: Application(UsesCleartextTraffic = true)]
  #endif
  ```

  After `adb reverse tcp:5294 tcp:5294`, `http://localhost:5294` on a Wear OS watch is your computer's port 5294.

## Functions of the watch

With `UseFunctionInvocation`, the model can use what only the watch knows. The app has the function:

```csharp
options.Tools = [AIFunctionFactory.Create(GetBattery, "get_battery")];
```

The server only tells the model about it, since the function runs on the watch. In the server's `ChatOptions`:

```csharp
Tools = [AIFunctionFactory.Create(() => "", "get_battery", "The battery level of the user's watch.").AsDeclarationOnly()],
```

Texts and numbers work as parameters and results. ⚠️ A type of your own needs a source-generated `JsonSerializerContext`, which
`AIFunctionFactory.Create` takes as the `TypeInfoResolver` of its `JsonSerializerOptions`. Without one it can fail on an Apple Watch only.

An app without such functions can send just the role and the text of each message, as JSON of its own. That left out about 4 MB in the test below.

## The package of a provider in the app

This is for a model in your own network, or for a first try with a key that you revoke afterwards. Give the client the app's `HttpClient`, as
.NET's own sockets have no network on an Apple Watch ([`WATCHIOUS023`](troubleshooting.md#watchious023)).

| Package | How it takes the `HttpClient` | With NativeAOT, as on an Apple Watch | Test app |
|---|---|---|---:|
| None: `BackendChatClient` | its constructor | works, no warnings | 9.0 MB |
| `Microsoft.Extensions.AI.OpenAI` 11.1.0 | `OpenAIClientOptions.Transport = new HttpClientPipelineTransport(http)` | works, no warnings | 11.6 MB |
| `OllamaSharp` 5.5.7 | `new OllamaApiClient(http, model, AppJsonContext.Default)` | works only with that `JsonSerializerContext`, 12 warnings | 7.0 MB |
| `Google.GenAI` 2.7.0 | `ClientOptions.HttpClientFactory = () => http` | works with `<GoogleGenAIRootAuthAssemblies>false</GoogleGenAIRootAuthAssemblies>` in the project, about 150 warnings | 31.4 MB |
| `Anthropic` 13.25.0 | `new AnthropicClient { HttpClient = http }` | 🛑 fails ([open issue](https://github.com/anthropics/anthropic-sdk-csharp/issues/79)), about 4,500 warnings | 39.6 MB |

Each one streamed an answer from a stand-in server on 26 December 2026, in a Release build for Windows on .NET 10 with NativeAOT and the JSON settings
of a watchOS app. The warnings are counted one by one (`TrimmerSingleWarn=false`), while a normal build sums them up per assembly. ⚠️ None of it was
tried on a watch, so try the package there before you decide. On your server all of them work.

## In the stores

- **App Store:** the app has to say that it shares personal data with a third-party AI, and to ask the user first
  ([guideline 5.1.2](https://developer.apple.com/app-store/review/guidelines/#data-use-and-sharing)). A dictated question can be personal data.
- **Google Play:** users must be able to report or flag offensive content inside the app
  ([AI-Generated Content](https://support.google.com/googleplay/android-developer/answer/13985936)).
