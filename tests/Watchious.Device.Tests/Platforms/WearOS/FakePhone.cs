using NativePhone = Com.Kebechet.Watchious.Messaging.FakePhone;

namespace Watchious.DeviceTests;

internal static class FakePhone
{
    // An answer goes to a connected phone only.
    public static bool GetsAnswers => false;

    public static void SendMessage(string json)
    {
        NativePhone.SendMessage(json);
    }

    public static void Ask(string json)
    {
        throw new NotSupportedException();
    }

    public static string? GetAnswer()
    {
        throw new NotSupportedException();
    }

    public static void UpdateApplicationContext(string json)
    {
        NativePhone.PutDataItem("/application_context", "context", json);
    }

    public static void TransferUserInfo(string json)
    {
        NativePhone.PutDataItem($"/userinfo/{Guid.NewGuid():N}", "userinfo", json);
    }
}
