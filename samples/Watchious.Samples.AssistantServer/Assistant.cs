using Microsoft.Extensions.AI;

namespace Watchious.Samples.AssistantServer;

// What the watch app must not have itself: the model with its key, the instructions and the limits.
public static class Assistant
{
    private static readonly ChatOptions Options = new()
    {
        Instructions = "You answer on a watch: one or two short sentences, without lists and Markdown.",
        MaxOutputTokens = 1000,
        // Only the declaration. The watch has the function.
        Tools = [AIFunctionFactory.Create(() => "", "get_battery", "The battery level of the user's watch.").AsDeclarationOnly()],
    };

    public static WebApplication Create(string url, IChatClient model)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(url);
        builder.Services.AddChatClient(model);
        var app = builder.Build();
        app.MapPost("/chat", (List<ChatMessage> messages, IChatClient chat, CancellationToken cancellationToken) =>
            TypedResults.ServerSentEvents(chat.GetStreamingResponseAsync(messages, Options, cancellationToken)));
        return app;
    }
}
