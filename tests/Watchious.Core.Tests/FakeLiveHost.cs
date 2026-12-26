using System.Buffers.Binary;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Shouldly;

namespace Watchious.Core.Tests;

internal readonly record struct LiveMessage(byte Kind, long Sequence, byte[] Bytes);

// Does what the live hosts do: applies each batch once, confirms it, and tells the server what it got.
internal sealed class FakeLiveHost(HttpClient http, string session)
{
    private const byte PatchBatch = 1;

    public HostTree Mirror { get; } = new();

    public long LastSequence { get; private set; }

    // To the watch's APIs, as {"call": ..., "arguments": ...}.
    public List<JsonElement> Calls { get; } = [];

    public static async Task<FakeLiveHost> StartAsync(HttpClient http, string platform, string route, object? watch, CancellationToken cancellationToken)
    {
        var start = await http.PostAsync($"live/start?platform={platform}", watch is null ? null : JsonContent.Create(watch), cancellationToken);
        var host = new FakeLiveHost(http, await start.Content.ReadAsStringAsync(cancellationToken));
        await host.SendAsync(new { route }, cancellationToken);
        return host;
    }

    public Task<HttpResponseMessage> SendAsync(object message, CancellationToken cancellationToken)
    {
        return http.PostAsJsonAsync($"live/events?session={session}", message, cancellationToken);
    }

    public Task<HttpResponseMessage> ClickAsync(UiNode node, CancellationToken cancellationToken)
    {
        return SendAsync(new { id = node.Events["click"], name = "click", value = (string?)null }, cancellationToken);
    }

    public bool Shows(string text)
    {
        return Mirror.Root.Descendants().Any(node => node.Content == text || (node.Attributes.TryGetValue("Value", out var value) && value == text));
    }

    public async Task ReceiveUntilAsync(Func<bool> isDone, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!isDone())
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "What the app should send didn't arrive.");
            var answer = await http.GetByteArrayAsync($"live/messages?session={session}&ack={LastSequence}", cancellationToken);
            foreach (var message in ReadMessages(answer).Where(message => message.Sequence > LastSequence))
            {
                LastSequence = message.Sequence;
                if (message.Kind == PatchBatch)
                {
                    Mirror.Apply(Patch.ReadAll(message.Bytes));
                    await SendAsync(new { applied = true }, cancellationToken);
                    continue;
                }

                var json = JsonDocument.Parse(message.Bytes).RootElement;
                json.TryGetProperty("call", out _).ShouldBeTrue(Encoding.UTF8.GetString(message.Bytes));
                Calls.Add(json);
            }
        }
    }

    public static List<LiveMessage> ReadMessages(byte[] answer)
    {
        var messages = new List<LiveMessage>();
        var offset = 0;
        while (offset < answer.Length)
        {
            var kind = answer[offset];
            var sequence = BinaryPrimitives.ReadInt64LittleEndian(answer.AsSpan(offset + 1, 8));
            var length = BinaryPrimitives.ReadInt32LittleEndian(answer.AsSpan(offset + 9, 4));
            messages.Add(new LiveMessage(kind, sequence, answer.AsSpan(offset + 13, length).ToArray()));
            offset += 13 + length;
        }

        return messages;
    }
}
