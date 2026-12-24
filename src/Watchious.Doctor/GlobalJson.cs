using System.Text.Json;

namespace Watchious.Doctor;

/// <summary>The global.json that applies to a folder, if one there or above it picks the .NET SDK.</summary>
public sealed record GlobalJson(string Path, string SdkVersion, string Content)
{
    private static readonly JsonDocumentOptions _options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static GlobalJson? Find(string folder)
    {
        for (var directory = new DirectoryInfo(folder); directory is not null; directory = directory.Parent)
        {
            var path = System.IO.Path.Combine(directory.FullName, "global.json");
            if (!File.Exists(path))
            {
                continue;
            }

            // dotnet stops at the first one, whether it picks an SDK or not.
            var content = File.ReadAllText(path);
            var version = SdkVersionIn(content);
            return version is null ? null : new GlobalJson(path, version, content);
        }

        return null;
    }

    private static string? SdkVersionIn(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content, _options);
            var hasSdk = document.RootElement.TryGetProperty("sdk", out var sdk) && sdk.ValueKind == JsonValueKind.Object;
            return hasSdk && sdk.TryGetProperty("version", out var version) ? version.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
