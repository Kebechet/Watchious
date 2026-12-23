using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The shared part of background transfers: the request, HttpClient's transfer and the app's handlers.
public sealed class BackgroundTransferTests : IDisposable
{
    private const string Content = "0123456789";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FileServer _server = new(Encoding.ASCII.GetBytes(Content));
    private readonly HttpTransfer _transfer;

    public BackgroundTransferTests()
    {
        Directory.CreateDirectory(_folder);
        _transfer = new HttpTransfer(new HttpClient(_server), PartialFolder);
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private string PartialFolder => Path.Combine(_folder, "partial");

    private string FilePath => Path.Combine(_folder, "files", "song.mp3");

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Download_ReplacesTheFileAndSendsTheHeaders()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, "old", CancellationToken);
        var request = CreateDownload(new BackgroundTransferOptions { Headers = new Dictionary<string, string> { ["Authorization"] = "Bearer abc" } });

        // Act
        var result = await _transfer.RunAsync(request, CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.StatusCode.ShouldBe(200);
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe(Content);
        _server.Requests.ShouldHaveSingleItem().Authorization.ShouldBe("Bearer abc");
        Directory.GetFiles(PartialFolder).ShouldBeEmpty();
    }

    [Fact]
    public async Task Download_AfterALostConnection_GoesOnWhereItStopped()
    {
        // Arrange
        var request = CreateDownload();
        _server.BreaksAfter = 4;
        await Should.ThrowAsync<HttpRequestException>(() => _transfer.RunAsync(request, CancellationToken));
        var existsMeanwhile = File.Exists(FilePath);
        _server.BreaksAfter = null;

        // Act
        var result = await _transfer.RunAsync(request, CancellationToken);

        // Assert
        existsMeanwhile.ShouldBeFalse();
        result.IsSuccess.ShouldBeTrue();
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe(Content);
        _server.Requests[1].Range.ShouldBe("bytes=4-");
    }

    [Theory]
    [InlineData("\"v2\"", false)]
    [InlineData("\"v1\"", true)]
    public async Task Download_ThatCantGoOn_StartsAgain(string newTag, bool isWeak)
    {
        // Arrange
        var request = CreateDownload();
        _server.BreaksAfter = 4;
        _server.Tag = new EntityTagHeaderValue("\"v1\"", isWeak);
        await Should.ThrowAsync<HttpRequestException>(() => _transfer.RunAsync(request, CancellationToken));
        _server.BreaksAfter = null;
        _server.Tag = new EntityTagHeaderValue(newTag, isWeak);
        _server.Content = "abcdefghij"u8.ToArray();

        // Act
        var result = await _transfer.RunAsync(request, CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe("abcdefghij");
    }

    [Fact]
    public async Task Download_WhosePartIsAlreadyWhole_StartsAgain()
    {
        // Arrange
        var request = CreateDownload();
        Directory.CreateDirectory(PartialFolder);
        await File.WriteAllTextAsync(Path.Combine(PartialFolder, request.Transfer.Id + ".part"), Content, CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(PartialFolder, request.Transfer.Id + ".etag"), _server.Tag.Tag, CancellationToken);

        // Act
        var result = await _transfer.RunAsync(request, CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe(Content);
    }

    [Fact]
    public async Task Download_OfAnErrorPage_KeepsTheOldFile()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, "old", CancellationToken);
        _server.StatusCode = HttpStatusCode.NotFound;

        // Act
        var result = await _transfer.RunAsync(CreateDownload(), CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBe(404);
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe("old");
    }

    [Fact]
    public async Task Download_OnAFasterNetwork_IsRequestedAgainThere()
    {
        // Arrange
        var network = new RecordingNetwork(_server);
        var sizes = new List<long>();
        var transfer = new HttpTransfer(new HttpClient(_server), PartialFolder, (size, _) =>
        {
            sizes.Add(size);
            return Task.FromResult<IDisposable?>(network);
        });

        // Act
        var result = await transfer.RunAsync(CreateDownload(), CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        sizes.ShouldBe([Content.Length]);
        _server.Requests.Count.ShouldBe(2);
        network.RequestsWhenReleased.ShouldBe(2);
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe(Content);
    }

    [Fact]
    public async Task Upload_SendsTheFileWithTheMethodAndContentType()
    {
        // Arrange
        var path = Path.Combine(_folder, "log.json");
        await File.WriteAllTextAsync(path, "{}", CancellationToken);
        var options = new BackgroundTransferOptions { Method = "PUT", Headers = new Dictionary<string, string> { ["content-type"] = "application/json" } };
        var request = BackgroundTransferRequest.CreateUpload(new Uri("https://example.com/logs"), path, options);

        // Act
        var result = await _transfer.RunAsync(BackgroundTransferRequest.FromJson(request.ToJson()), CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var received = _server.Requests.ShouldHaveSingleItem();
        received.Method.ShouldBe("PUT");
        received.ContentType.ShouldBe("application/json");
        received.Body.ShouldBe("{}");
    }

    [Fact]
    public async Task Upload_OfAFileThatIsGone_IsAResult()
    {
        // Arrange
        var path = Path.Combine(_folder, "log.json");
        await File.WriteAllTextAsync(path, "{}", CancellationToken);
        var request = BackgroundTransferRequest.CreateUpload(new Uri("https://example.com/logs"), path, options: null);
        File.Delete(path);

        // Act
        var result = await _transfer.RunAsync(request, CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeFalse();
        result.StatusCode.ShouldBeNull();
        result.Error.ShouldNotBeNull();
    }

    [Fact]
    public void Create_RejectsWhatCantWork()
    {
        // Arrange
        var uri = new Uri("https://example.com/song.mp3");

        // Act
        var relativePath = () => BackgroundTransferRequest.CreateDownload(uri, "song.mp3", options: null);
        var otherScheme = () => BackgroundTransferRequest.CreateDownload(new Uri("ftp://example.com/song.mp3"), FilePath, options: null);
        var missingFile = () => BackgroundTransferRequest.CreateUpload(uri, FilePath, options: null);

        // Assert
        relativePath.ShouldThrow<ArgumentException>();
        otherScheme.ShouldThrow<ArgumentException>();
        missingFile.ShouldThrow<FileNotFoundException>();
    }

    [Fact]
    public async Task Results_ReachEveryHandlerAndReportOneThatThrows()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var log = new List<BackgroundTransferResult>();
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<ReadingPage>();
        builder.AddBackgroundTransferHandler<LoggingHandler>();
        builder.AddBackgroundTransferHandler<ThrowingHandler>();
        builder.Services.AddSingleton(log);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        await using var app = builder.Build();
        var result = new BackgroundTransferResult(CreateDownload().Transfer, 200, Error: null);

        // Act
        await app.Services.GetRequiredService<BackgroundTransferResults>().HandleAsync(result, CancellationToken);

        // Assert
        log.ShouldBe([result]);
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No space");
    }

    [Fact]
    public async Task Preview_DownloadsAtOnce()
    {
        // Arrange
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var finished = new TaskCompletionSource<BackgroundTransferResult>();
        using var transfers = new PreviewBackgroundTransfers(new BackgroundTransferResults((result, _) =>
        {
            finished.SetResult(result);
            return Task.CompletedTask;
        }));

        // Act
        var id = await transfers.EnqueueDownloadAsync(new Uri($"http://{listener.LocalEndpoint}/song.mp3"), FilePath, options: null);
        var pending = await transfers.GetPendingAsync();
        using (var client = await listener.AcceptTcpClientAsync(CancellationToken))
        {
            // Closing a connection with an unread request resets it, and the answer can get lost.
            await client.GetStream().ReadAtLeastAsync(new byte[1024], 1, cancellationToken: CancellationToken);
            await client.GetStream().WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi"u8.ToArray(), CancellationToken);
        }

        var result = await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken);

        // Assert
        pending.ShouldHaveSingleItem().Id.ShouldBe(id);
        result.IsSuccess.ShouldBeTrue();
        (await File.ReadAllTextAsync(FilePath, CancellationToken)).ShouldBe("hi");
        (await transfers.GetPendingAsync()).ShouldBeEmpty();
    }

    private BackgroundTransferRequest CreateDownload(BackgroundTransferOptions? options = null)
    {
        return BackgroundTransferRequest.CreateDownload(new Uri("https://example.com/song.mp3"), FilePath, options);
    }

    private sealed class LoggingHandler(List<BackgroundTransferResult> log) : IBackgroundTransferHandler
    {
        public Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken)
        {
            log.Add(result);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingHandler : IBackgroundTransferHandler
    {
        public Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken)
        {
            throw new IOException("No space");
        }
    }

    private sealed class RecordingNetwork(FileServer server) : IDisposable
    {
        public int RequestsWhenReleased { get; private set; }

        public void Dispose()
        {
            RequestsWhenReleased = server.Requests.Count;
        }
    }

    private sealed record ReceivedRequest(string Method, string? Authorization, string? Range, string? ContentType, string? Body);

    // A server with one file, which understands Range and If-Range.
    private sealed class FileServer(byte[] content) : HttpMessageHandler
    {
        public byte[] Content { get; set; } = content;

        public EntityTagHeaderValue Tag { get; set; } = new("\"v1\"");

        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

        public int? BreaksAfter { get; set; }

        public List<ReceivedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new ReceivedRequest(
                request.Method.Method,
                request.Headers.Authorization?.ToString(),
                request.Headers.Range?.ToString(),
                request.Content?.Headers.ContentType?.ToString(),
                body));

            var start = request.Headers.IfRange?.EntityTag?.Equals(Tag) ?? false ? (int)request.Headers.Range!.Ranges.Single().From!.Value : 0;
            if (start >= Content.Length)
            {
                return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);
            }

            var bytes = Content[start..];
            var response = new HttpResponseMessage(StatusCode == HttpStatusCode.OK && start > 0 ? HttpStatusCode.PartialContent : StatusCode)
            {
                Content = BreaksAfter is null ? new ByteArrayContent(bytes) : new StreamContent(new BreakingStream(bytes[..BreaksAfter.Value])),
            };
            response.Headers.ETag = Tag;
            return response;
        }
    }

    // Fails where another stream would end, as a lost connection does.
    private sealed class BreakingStream(byte[] content) : MemoryStream(content)
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            return read > 0 ? read : throw new IOException("The connection is lost.");
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            return read > 0 ? read : throw new IOException("The connection is lost.");
        }

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await base.CopyToAsync(destination, bufferSize, cancellationToken);
            throw new IOException("The connection is lost.");
        }
    }
}
