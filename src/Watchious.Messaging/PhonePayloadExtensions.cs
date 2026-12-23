using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Watchious.Messaging;

// Objects instead of dictionaries of strings. The object travels as JSON in the value "payload", so that the phone app reads it
// from the plugin's dictionary with the same type:
//     JsonSerializer.Deserialize<WorkoutDto>(args.Data["payload"])
// typeInfo comes from a JsonSerializerContext of the app, as NativeAOT needs it.
public static class PhonePayloadExtensions
{
    public const string PayloadKey = "payload";

    public static Task SendMessageAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.SendMessageAsync(ToPayload(value, typeInfo));
    }

    public static async Task<TReply> SendMessageWithReplyAsync<TRequest, TReply>(
        this IPhoneMessaging messaging,
        TRequest request,
        JsonTypeInfo<TRequest> requestTypeInfo,
        JsonTypeInfo<TReply> replyTypeInfo,
        TimeSpan? timeout = null)
    {
        var answer = await messaging.SendMessageWithReplyAsync(ToPayload(request, requestTypeInfo), timeout);
        return answer.TryGetPayload(replyTypeInfo, out var reply)
            ? reply
            : throw new InvalidOperationException($"The phone's answer has no {typeof(TReply).Name} in \"{PayloadKey}\".");
    }

    public static Task TransferUserInfoAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.TransferUserInfoAsync(ToPayload(value, typeInfo));
    }

    public static Task UpdateApplicationContextAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.UpdateApplicationContextAsync(ToPayload(value, typeInfo));
    }

    public static Task ReplyAsync<T>(this PhoneMessageReceivedEventArgs message, T value, JsonTypeInfo<T> typeInfo)
    {
        return message.ReplyAsync(ToPayload(value, typeInfo));
    }

    public static bool TryGetPayload<T>(this PhoneMessageReceivedEventArgs message, JsonTypeInfo<T> typeInfo, [MaybeNullWhen(false)] out T value)
    {
        return message.Message.TryGetPayload(typeInfo, out value);
    }

    // Also for a user info, the application context and the metadata of a file. False when there is no payload, or one that isn't
    // JSON for T.
    public static bool TryGetPayload<T>(this IReadOnlyDictionary<string, string> values, JsonTypeInfo<T> typeInfo, [MaybeNullWhen(false)] out T value)
    {
        value = default;
        if (!values.TryGetValue(PayloadKey, out var json))
        {
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize(json, typeInfo);
            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static Dictionary<string, string> ToPayload<T>(T value, JsonTypeInfo<T> typeInfo)
    {
        return new Dictionary<string, string> { [PayloadKey] = JsonSerializer.Serialize(value, typeInfo) };
    }
}
