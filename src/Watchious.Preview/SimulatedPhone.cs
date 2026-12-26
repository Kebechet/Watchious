using System.Text.Json;
using Watchious.Essentials;

namespace Watchious.Preview;

internal sealed class SimulatedPhone : ISimulatedPhone, IDisposable
{
    private readonly PreviewWatch _watch;

    public SimulatedPhone(PreviewWatch watch)
    {
        _watch = watch;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public event Action? Changed;

    public event Action<PhoneDelivery, string>? Sending;

    public event Action<PhoneDelivery, string>? Received;

    public Func<string, string?>? FindReply { get; set; }

    // Wear OS tells of the phone, an Apple Watch of the phone's app.
    public bool IsReachable => _watch.Settings.IsPhoneInReach && (_watch.Platform == PreviewPlatform.WearOS || IsAppInstalled);

    public bool IsAppInstalled => _watch.Settings.IsPhoneAppInstalled;

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
    }

    public void Send(PhoneDelivery delivery, string values)
    {
        if (Sending is null)
        {
            Show(delivery, values, isFromWatch: false, "not sent, as the app has no AddPhoneMessaging()");
            return;
        }

        Sending.Invoke(delivery, values);
    }

    public string? ReadScript()
    {
        var path = _watch.SimulationDirectory is null ? null : Path.Combine(_watch.SimulationDirectory, "phone.json");
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public void Receive(PhoneDelivery delivery, string values)
    {
        Received?.Invoke(delivery, values);
    }

    public void Show(PhoneDelivery delivery, string values, bool isFromWatch, string? note)
    {
        _watch.SendToPage(new { phone = new { kind = JsonNamingPolicy.CamelCase.ConvertName(delivery.ToString()), values, isFromWatch, note } });
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        var settings = _watch.Settings;
        if (settings.IsPhoneInReach != previous.IsPhoneInReach || settings.IsPhoneAppInstalled != previous.IsPhoneAppInstalled)
        {
            Changed?.Invoke();
        }
    }
}
