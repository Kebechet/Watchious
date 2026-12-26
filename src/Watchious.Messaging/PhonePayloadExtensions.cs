using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Watchious.Messaging;

/// <summary>Sends and reads objects instead of dictionaries of strings.</summary>
/// <remarks>
/// The object travels as JSON in the value "payload", so that the phone app reads it from the plugin's dictionary with the same
/// type:
/// <code>
/// JsonSerializer.Deserialize&lt;WorkoutDto&gt;(args.Data["payload"])
/// </code>
/// typeInfo comes from a JsonSerializerContext of the app, as NativeAOT needs it.
/// </remarks>
public static class PhonePayloadExtensions
{
    /// <summary>The name of the value that has the object's JSON.</summary>
    public const string PayloadKey = "payload";

    /// <summary>Sends an object to the phone app now.</summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="messaging">The connection to the phone.</param>
    /// <param name="value">The object.</param>
    /// <param name="typeInfo">How it is written as JSON.</param>
    /// <returns>As IPhoneMessaging.SendMessageAsync.</returns>
    public static Task SendMessageAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.SendMessageAsync(ToPayload(value, typeInfo));
    }

    /// <summary>Sends an object and waits for an object as the phone's answer.</summary>
    /// <typeparam name="TRequest">The type of the object that is sent.</typeparam>
    /// <typeparam name="TReply">The type of the answer.</typeparam>
    /// <param name="messaging">The connection to the phone.</param>
    /// <param name="request">The object.</param>
    /// <param name="requestTypeInfo">How it is written as JSON.</param>
    /// <param name="replyTypeInfo">How the answer is read.</param>
    /// <param name="timeout">How long to wait. 5 seconds by default.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="TimeoutException">The phone didn't answer in time.</exception>
    /// <exception cref="InvalidOperationException">The answer has no such object.</exception>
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

    /// <summary>
    /// Sends an object that has to arrive, also when the phone is out of range now or the watch app is closed meanwhile.
    /// </summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="messaging">The connection to the phone.</param>
    /// <param name="value">The object.</param>
    /// <param name="typeInfo">How it is written as JSON.</param>
    /// <returns>A task that completes when the watch has queued it.</returns>
    public static Task TransferUserInfoAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.TransferUserInfoAsync(ToPayload(value, typeInfo));
    }

    /// <summary>Sets an object as the latest state for the phone, which it gets even if it isn't running now.</summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="messaging">The connection to the phone.</param>
    /// <param name="value">The object.</param>
    /// <param name="typeInfo">How it is written as JSON.</param>
    /// <returns>A task that ends once the watch has it.</returns>
    public static Task UpdateApplicationContextAsync<T>(this IPhoneMessaging messaging, T value, JsonTypeInfo<T> typeInfo)
    {
        return messaging.UpdateApplicationContextAsync(ToPayload(value, typeInfo));
    }

    /// <summary>Answers a message with an object.</summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="message">The message from the phone.</param>
    /// <param name="value">The object.</param>
    /// <param name="typeInfo">How it is written as JSON.</param>
    /// <returns>A task that ends once it is sent.</returns>
    public static Task ReplyAsync<T>(this PhoneMessageReceivedEventArgs message, T value, JsonTypeInfo<T> typeInfo)
    {
        return message.ReplyAsync(ToPayload(value, typeInfo));
    }

    /// <summary>Reads the object in a message.</summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="message">The message from the phone.</param>
    /// <param name="typeInfo">How the object is read.</param>
    /// <param name="value">The object.</param>
    /// <returns>False when there is no payload, or one that isn't JSON for T.</returns>
    public static bool TryGetPayload<T>(this PhoneMessageReceivedEventArgs message, JsonTypeInfo<T> typeInfo, [MaybeNullWhen(false)] out T value)
    {
        return message.Message.TryGetPayload(typeInfo, out value);
    }

    /// <summary>Reads the object in a user info, the application context or the metadata of a file.</summary>
    /// <typeparam name="T">The object's type.</typeparam>
    /// <param name="values">What the phone sent.</param>
    /// <param name="typeInfo">How the object is read.</param>
    /// <param name="value">The object.</param>
    /// <returns>False when there is no payload, or one that isn't JSON for T.</returns>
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
