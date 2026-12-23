using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Essentials;

// All that the host needs for a transfer. It keeps it until the transfer has ended.
internal sealed record BackgroundTransferRequest(
    BackgroundTransfer Transfer,
    string Method,
    IReadOnlyDictionary<string, string> Headers,
    bool RequiresUnmeteredNetwork,
    DateTimeOffset EnqueuedAt)
{
    private const string ContentType = "Content-Type";

    public static BackgroundTransferRequest CreateDownload(Uri uri, string destinationPath, BackgroundTransferOptions? options)
    {
        return Create(uri, destinationPath, isUpload: false, "GET", options?.Headers ?? new Dictionary<string, string>(), options);
    }

    public static BackgroundTransferRequest CreateUpload(Uri uri, string filePath, BackgroundTransferOptions? options)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("There is no such file to upload.", filePath);
        }

        var headers = new Dictionary<string, string>(options?.Headers ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        headers.TryAdd(ContentType, "application/octet-stream");
        return Create(uri, filePath, isUpload: true, options?.Method ?? "POST", headers, options);
    }

    public static BackgroundTransferRequest FromJson(string json)
    {
        return JsonSerializer.Deserialize(json, BackgroundTransferJsonContext.Default.BackgroundTransferRequest)!;
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, BackgroundTransferJsonContext.Default.BackgroundTransferRequest);
    }

    private static BackgroundTransferRequest Create(
        Uri uri,
        string path,
        bool isUpload,
        string method,
        IReadOnlyDictionary<string, string> headers,
        BackgroundTransferOptions? options)
    {
        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"'{uri}' is no http or https address.", nameof(uri));
        }

        // A relative one would mean another file once the watch starts the app again.
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"'{path}' has to be a full path, such as one in IFileSystem.AppDataDirectory.", nameof(path));
        }

        var transfer = new BackgroundTransfer(Guid.NewGuid().ToString("N"), uri, path, isUpload);
        return new BackgroundTransferRequest(transfer, method, headers, options?.RequiresUnmeteredNetwork ?? false, DateTimeOffset.UtcNow);
    }
}

// The names are also those of platforms/watchOS/Host/BackgroundTransfers.swift.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(BackgroundTransferRequest))]
[JsonSerializable(typeof(BackgroundTransferResult))]
[JsonSerializable(typeof(List<BackgroundTransferResult>))]
[JsonSerializable(typeof(List<BackgroundTransfer>))]
internal sealed partial class BackgroundTransferJsonContext : JsonSerializerContext;
