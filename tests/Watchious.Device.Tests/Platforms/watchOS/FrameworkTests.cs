using AuthenticationServices;
using AVFoundation;
using CloudKit;
using CoreBluetooth;
using CoreLocation;
using CoreMotion;
using Foundation;
using HealthKit;
using Security;
using StoreKit;
using UserNotifications;
using WatchConnectivity;
using Xunit;

namespace Watchious.DeviceTests;

// One small call into each of Apple's frameworks through .NET for iOS's bindings, as an app's own C# in Platforms/watchOS makes it.
// The README's table of frameworks is about them.
public sealed class FrameworkTests
{
    public void Foundation()
    {
        using var data = NSData.FromString("Žltý kôň");
        using var formatter = new NSNumberFormatter { NumberStyle = NSNumberFormatterStyle.Decimal, Locale = new NSLocale("en_US") };

        Assert.True(NSProcessInfo.ProcessInfo.OperatingSystemVersion.Major >= 27);
        Assert.Equal("Žltý kôň", NSString.FromData(data, NSStringEncoding.UTF8)?.ToString());
        Assert.Equal("1,234.5", formatter.StringFromNumber(1234.5));
        Assert.True(NSBundle.MainBundle.ObjectForInfoDictionary("WKApplication") is not null);
    }

    public void CoreLocation()
    {
        using var bratislava = new CLLocation(48.1486, 17.1077);
        using var kosice = new CLLocation(48.7164, 21.2611);
        using var manager = new CLLocationManager();

        Assert.InRange(bratislava.DistanceFrom(kosice), 300_000, 320_000);
        Assert.True(Enum.IsDefined(manager.AuthorizationStatus));
    }

    public void CoreMotion()
    {
        using var manager = new CMMotionManager();

        Assert.False(manager.AccelerometerActive);
        Assert.True(Enum.IsDefined(CMPedometer.AuthorizationStatus));
    }

    public async Task HealthKit()
    {
        using var store = new HKHealthStore();
        using var steps = HKQuantityType.Create(HKQuantityTypeIdentifier.StepCount)!;
        using var quantity = HKQuantity.FromQuantity(HKUnit.FromString("km"), 1.5);
        var answered = new TaskCompletionSource<NSError?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var query = new HKSampleQuery(steps, null, 1, null, (_, _, error) => answered.TrySetResult(error));

        Assert.True(HKHealthStore.IsHealthDataAvailable);
        Assert.Equal(1500, quantity.GetDoubleValue(HKUnit.Meter), 3);
        store.ExecuteQuery(query);
        var error = await answered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.True(error is null || error.Domain == "com.apple.healthkit", error?.LocalizedDescription);
    }

    public void AVFoundation()
    {
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.Playback, AVAudioSessionCategoryOptions.MixWithOthers, out var error);

        Assert.Null(error);
        Assert.Equal(AVAudioSessionCategory.Playback, AVAudioSessionCategoryExtensions.GetValue(session.Category));
        Assert.NotEmpty(AVSpeechSynthesisVoice.GetSpeechVoices());
    }

    public void CoreBluetooth()
    {
        using var heartRate = CBUUID.FromString("180D");

        Assert.Equal("180D", heartRate.Uuid);
        Assert.True(Enum.IsDefined(CBManager.Authorization));
    }

    // The older StoreKit, which Apple has deprecated: the newer one is for Swift only and has no C# bindings.
#pragma warning disable CA1422
    public void StoreKit()
    {
        _ = SKPaymentQueue.CanMakePayments;
        Assert.Empty(SKPaymentQueue.DefaultQueue.Transactions);
    }
#pragma warning restore CA1422

    public async Task AuthenticationServices()
    {
        using var provider = new ASAuthorizationAppleIdProvider();
        using var request = provider.CreateRequest();
        request.RequestedScopes = [ASAuthorizationScope.Email];
        var answered = new TaskCompletionSource<NSError?>(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.Equal([ASAuthorizationScope.Email], request.RequestedScopes);
        provider.GetCredentialState("nobody", (_, error) => answered.TrySetResult(error));
        await answered.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }

    public void CloudKit()
    {
        using var id = new CKRecordID("first");
        using var record = new CKRecord("Workout", id);
        record["title"] = new NSString("Run");

        Assert.Equal("Run", record["title"]?.ToString());
        Assert.Equal("first", record.Id.RecordName);
    }

    public async Task UserNotifications()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();

        Assert.True(Enum.IsDefined(settings.AuthorizationStatus));
    }

    public void WatchConnectivity()
    {
        Assert.True(WCSession.IsSupported);
        Assert.True(Enum.IsDefined(WCSession.DefaultSession.ActivationState));
    }

    public void Security()
    {
        using var query = new SecRecord(SecKind.GenericPassword) { Service = "nothing", Account = "nobody" };

        SecKeyChain.QueryAsRecord(query, out var status);

        Assert.Equal(SecStatusCode.ItemNotFound, status);
    }
}
