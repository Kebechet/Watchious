using System.Text.Json;
using Android.App;
using Android.Gms.Extensions;
using Android.Gms.Wearable;
using Android.Runtime;

namespace Watchious.Samples.Phone.Platforms.Android;

// Google Play services start this for a user info from the watch also when the phone app is closed, unlike the plugin's
// UserInfoReceived. The Data Layer keeps a user info on both devices until one of them deletes it.
[Service(Exported = true)]
[IntentFilter(["com.google.android.gms.wearable.DATA_CHANGED"], DataScheme = "wear", DataHost = "*", DataPathPrefix = "/userinfo/")]
public sealed class WatchWorkoutService : WearableListenerService
{
    // Runs on a background thread, and Google Play services may stop the service once it returns.
    public override void OnDataChanged(DataEventBuffer dataEvents)
    {
        foreach (var dataEvent in Enumerable.Range(0, dataEvents.Count).Select(index => dataEvents.Get(index).JavaCast<IDataEvent>()!))
        {
            if (dataEvent.Type != DataEvent.TypeChanged)
            {
                continue;
            }

            var userInfo = DataMapItem.FromDataItem(dataEvent.DataItem).DataMap.GetString("userinfo");
            if (userInfo is not null)
            {
                TakeAsync(dataEvent.DataItem.Uri, userInfo).GetAwaiter().GetResult();
            }
        }
    }

    private async Task TakeAsync(global::Android.Net.Uri uri, string userInfo)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(userInfo)!;
        if (!values.TryGetValue("payload", out var payload))
        {
            return;
        }

        var workouts = IPlatformApplication.Current!.Services.GetRequiredService<WatchWorkouts>();
        var result = await workouts.AddAsync(payload.GetString()!);
        Console.WriteLine($"[Watchious Phone] Finished workout: {result}");
        await WearableClass.GetDataClient(this).DeleteDataItems(uri).AsAsync();
    }
}
