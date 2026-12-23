using System.Net;
using System.Net.Http.Headers;

namespace Watchious.Essentials;

// Runs a background transfer with HttpClient, for Wear OS and the preview; watchOS does it itself. A download that was
// interrupted goes on where it stopped, if the server can do that and the file is still the same one there.
// useNetworkFor may switch to a faster network for this many bytes, until what it returns is disposed.
internal sealed class HttpTransfer(HttpClient client, string partialFolder, Func<long, CancellationToken, Task<IDisposable?>>? useNetworkFor = null)
{
    // Throws when the connection fails, which is worth another try. What another try can't change is a result.
    public async Task<BackgroundTransferResult> RunAsync(BackgroundTransferRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var statusCode = request.Transfer.IsUpload
                ? await UploadAsync(request, cancellationToken)
                : await DownloadAsync(request, canSwitchNetwork: true, cancellationToken);
            return new BackgroundTransferResult(request.Transfer, (int)statusCode, Error: null);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return new BackgroundTransferResult(request.Transfer, StatusCode: null, exception.Message);
        }
    }

    public void DeletePartialFile(string id)
    {
        if (!Directory.Exists(partialFolder))
        {
            return;
        }

        File.Delete(GetPartPath(id));
        File.Delete(GetTagPath(id));
    }

    private async Task<HttpStatusCode> UploadAsync(BackgroundTransferRequest request, CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(request.Transfer.FilePath);
        using var network = await UseNetworkForAsync(file.Length, cancellationToken);
        using var message = CreateMessage(request, new StreamContent(file));
        using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> DownloadAsync(BackgroundTransferRequest request, bool canSwitchNetwork, CancellationToken cancellationToken)
    {
        var partPath = GetPartPath(request.Transfer.Id);
        var tagPath = GetTagPath(request.Transfer.Id);
        using var message = CreateMessage(request, content: null);
        if (File.Exists(partPath) && File.Exists(tagPath))
        {
            message.Headers.Range = new RangeHeaderValue(new FileInfo(partPath).Length, null);
            message.Headers.TryAddWithoutValidation("If-Range", await File.ReadAllTextAsync(tagPath, cancellationToken));
        }

        using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && message.Headers.Range is not null)
        {
            DeletePartialFile(request.Transfer.Id);
            return await DownloadAsync(request, canSwitchNetwork, cancellationToken);
        }

        if (!response.IsSuccessStatusCode)
        {
            DeletePartialFile(request.Transfer.Id);
            return response.StatusCode;
        }

        // Only now is the size known, so on another network the request is made again.
        if (canSwitchNetwork)
        {
            using var network = await UseNetworkForAsync(response.Content.Headers.ContentLength ?? 0, cancellationToken);
            if (network is not null)
            {
                response.Dispose();
                return await DownloadAsync(request, canSwitchNetwork: false, cancellationToken);
            }
        }

        var isRest = response.StatusCode == HttpStatusCode.PartialContent;
        if (!isRest)
        {
            Directory.CreateDirectory(partialFolder);
            DeletePartialFile(request.Transfer.Id);
            // A weak tag doesn't promise the same bytes.
            if (response.Headers.ETag is not null && !response.Headers.ETag.IsWeak)
            {
                await File.WriteAllTextAsync(tagPath, response.Headers.ETag.Tag, cancellationToken);
            }
        }

        await using (var part = new FileStream(partPath, isRest ? FileMode.Append : FileMode.Create))
        {
            await response.Content.CopyToAsync(part, cancellationToken);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(request.Transfer.FilePath)!);
        File.Move(partPath, request.Transfer.FilePath, overwrite: true);
        File.Delete(tagPath);
        return HttpStatusCode.OK;
    }

    private Task<IDisposable?> UseNetworkForAsync(long size, CancellationToken cancellationToken)
    {
        return useNetworkFor is null ? Task.FromResult<IDisposable?>(null) : useNetworkFor(size, cancellationToken);
    }

    private static HttpRequestMessage CreateMessage(BackgroundTransferRequest request, HttpContent? content)
    {
        var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Transfer.Uri) { Content = content };
        foreach (var (name, value) in request.Headers)
        {
            if (!message.Headers.TryAddWithoutValidation(name, value))
            {
                content?.Headers.TryAddWithoutValidation(name, value);
            }
        }

        return message;
    }

    private string GetPartPath(string id)
    {
        return Path.Combine(partialFolder, id + ".part");
    }

    private string GetTagPath(string id)
    {
        return Path.Combine(partialFolder, id + ".etag");
    }
}
