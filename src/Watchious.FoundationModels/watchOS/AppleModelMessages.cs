using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.FoundationModels;

// The JSON between AppleModel and FoundationModels.swift.
internal static class AppleModelMessages
{
    public static string Write(ModelRequest request)
    {
        return JsonSerializer.Serialize(request, AppleModelJsonContext.Default.ModelRequest);
    }

    public static AppleModelMessage Read(string json)
    {
        return JsonSerializer.Deserialize(json, AppleModelJsonContext.Default.AppleModelMessage)
            ?? throw new JsonException("The watch's message is empty.");
    }
}

// WatchiousModelMessage in Swift: a longer text, or the end with one of the others.
internal sealed record AppleModelMessage
{
    public string? Text { get; init; }

    public ModelUsage? Usage { get; init; }

    public IReadOnlyList<ModelCall>? Calls { get; init; }

    public IReadOnlyList<ModelThought>? Thoughts { get; init; }

    public bool IsRefused { get; init; }

    // A PrivateCloudComputeError by its name.
    public PrivateCloudComputeError? Error { get; init; }

    public string? Reason { get; init; }

    // Seconds since 1970.
    public double? ResetsAt { get; init; }

    [JsonIgnore]
    public bool IsEnd => Usage is not null || IsRefused || Error is not null;

    public PrivateCloudComputeException? CreateException()
    {
        return Error is null ? null : new PrivateCloudComputeException(Error.Value, Reason ?? "", ReadTime(ResetsAt));
    }

    public static DateTimeOffset? ReadTime(double? seconds)
    {
        return seconds is null ? null : DateTimeOffset.UnixEpoch.AddSeconds(seconds.Value);
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ModelRequest))]
[JsonSerializable(typeof(AppleModelMessage))]
internal sealed partial class AppleModelJsonContext : JsonSerializerContext;
