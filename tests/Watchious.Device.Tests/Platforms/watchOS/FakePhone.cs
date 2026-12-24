using System.Runtime.InteropServices;

namespace Watchious.DeviceTests;

internal static partial class FakePhone
{
    public static bool GetsAnswers => true;

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_phone_message", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void SendMessage(string json);

    // The answer, as JSON, comes with GetAnswer.
    [LibraryImport("__Internal", EntryPoint = "watchious_tests_phone_ask", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void Ask(string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_phone_answer", StringMarshalling = StringMarshalling.Utf8)]
    public static partial string? GetAnswer();

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_phone_context", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void UpdateApplicationContext(string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_tests_phone_user_info", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void TransferUserInfo(string json);
}
