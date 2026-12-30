using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Watchious.Garmin;

namespace Watchious.Core.Tests.Garmin;

// Asks the phone as platforms/Garmin/source/Phone.mc does.
internal sealed class FakeGarminWatch : IDisposable
{
    private readonly HttpClient _http;

    public FakeGarminWatch(int port, string key = "00112233445566778899aabbccddeeff")
    {
        // As GarminServer.
        var host = OperatingSystem.IsWindows() ? "localhost" : "127.0.0.1";
        _http = new HttpClient { BaseAddress = new Uri($"http://{host}:{port}") };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", key);
    }

    public int Version { get; private set; }

    public string? Code { get; private set; }

    public string Key { get; private set; } = "";

    public string? Title { get; private set; }

    public bool CanGoBack { get; private set; }

    public IReadOnlyList<GarminRow> Rows { get; private set; } = [];

    public IEnumerable<string> Texts => Rows.Select(row => row.Detail is null ? row.Text : $"{row.Text}: {row.Detail}");

    public void Dispose()
    {
        _http.Dispose();
    }

    // Whether the phone had something new.
    public async Task<bool> AskAsync(string? select = null)
    {
        using var response = await SendAsync(HttpMethod.Post, GarminServer.Path, select is null ? new { version = Version } : new { version = Version, select });
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        Code = answer.TryGetProperty("code", out var code) ? code.GetString() : null;
        if (!answer.TryGetProperty("rows", out var rows))
        {
            return false;
        }

        Version = answer.GetProperty("version").GetInt32();
        Key = answer.GetProperty("key").GetString()!;
        Title = answer.TryGetProperty("title", out var title) ? title.GetString() : null;
        CanGoBack = answer.GetProperty("back").GetBoolean();
        Rows = [.. rows.EnumerateArray().Select(row => new GarminRow(
            row.GetProperty("text").GetString()!,
            row.TryGetProperty("detail", out var detail) ? detail.GetString() : null,
            row.TryGetProperty("id", out var id) ? id.GetString() : null,
            row.TryGetProperty("on", out var isOn) ? isOn.GetBoolean() : null))];
        return true;
    }

    // The user selects a row, and the watch shows what comes of it.
    public Task<bool> SelectAsync(string text)
    {
        return AskAsync(Rows.First(row => row.Text == text).Id ?? throw new InvalidOperationException($"The row \"{text}\" does nothing."));
    }

    public Task<bool> GoBackAsync()
    {
        return AskAsync("back");
    }

    public async Task WaitForAsync(Func<bool> condition)
    {
        while (!condition())
        {
            await AskAsync();
        }
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            // Garmin's app sends a length, not chunks.
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        return _http.SendAsync(request);
    }
}
