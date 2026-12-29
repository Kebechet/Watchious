using Android.App;
using Android.BillingClient.Api;
using Android.OS;
using Android.Runtime;
using Purchase = Android.BillingClient.Api.Purchase;

namespace Watchious.DeviceTests;

// Stands in for Google Play, which sells nothing without an account and an app in the Play Console.
internal sealed class FakePlay(IPurchasesUpdatedListener listener) : BillingClient
{
    private volatile bool _isReady;

    // The product details and purchases as JSON, as Google Play sends them to the library. Every question gets all of them, since the
    // library doesn't tell which ids it is about.
    public List<string> Subscriptions { get; } = [];

    public List<string> OneTimeProducts { get; } = [];

    public List<string> Purchases { get; } = [];

    public Queue<BillingResponseCode> ConnectionResults { get; } = new();

    public int Connections { get; private set; }

    public List<string> Acknowledged { get; } = [];

    public BillingResponseCode AcknowledgeResult { get; set; } = BillingResponseCode.Ok;

    public BillingResponseCode QueryResult { get; set; } = BillingResponseCode.Ok;

    public BillingResponseCode LaunchResult { get; set; } = BillingResponseCode.Ok;

    // What the user does on Google Play's screen.
    public Action OnLaunched { get; set; } = () => { };

    public BillingFlowParams? Launched { get; private set; }

    public bool WasLaunchedOnMainThread { get; private set; }

    public override bool IsReady => _isReady;

    public override ConnectionState ConnectionState => throw new NotSupportedException();

    public static BillingResult CreateResult(BillingResponseCode code)
    {
        return BillingResult.NewBuilder().SetResponseCode((int)code).SetDebugMessage($"The fake says {code}").Build();
    }

    public void Answer(BillingResponseCode code, params string[] purchases)
    {
        listener.OnPurchasesUpdated(CreateResult(code), code == BillingResponseCode.Ok ? [.. purchases.Select(CreatePurchase)] : null);
    }

    public override void StartConnection(IBillingClientStateListener p0)
    {
        Connections++;
        var code = ConnectionResults.TryDequeue(out var result) ? result : BillingResponseCode.Ok;
        _isReady = code == BillingResponseCode.Ok;
        p0.OnBillingSetupFinished(CreateResult(code));
    }

    public override void EndConnection()
    {
        _isReady = false;
    }

    public override void QueryProductDetails(QueryProductDetailsParams p0, IProductDetailsResponseListener p1)
    {
        // The library has no public name for the type of the question.
        var details = p0.Zzb() == ProductType.Subs ? Subscriptions : OneTimeProducts;
        var isKnown = QueryResult == BillingResponseCode.Ok;
        p1.OnProductDetailsResponse(CreateResult(QueryResult), QueryProductDetailsResult.Create(isKnown ? [.. details.Select(CreateDetails)] : [], []));
    }

    public override void QueryPurchases(QueryPurchasesParams p0, IPurchasesResponseListener p1)
    {
        var isSubscription = p0.Zza() == ProductType.Subs;
        p1.OnQueryPurchasesResponse(
            CreateResult(QueryResult),
            [.. Purchases.Where(purchase => purchase.Contains("\"autoRenewing\"") == isSubscription).Select(CreatePurchase)]);
    }

    public override BillingResult LaunchBillingFlow(Activity p0, BillingFlowParams p1)
    {
        Launched = p1;
        WasLaunchedOnMainThread = Looper.MainLooper!.IsCurrentThread;
        if (LaunchResult == BillingResponseCode.Ok)
        {
            OnLaunched();
        }

        return CreateResult(LaunchResult);
    }

    public override void AcknowledgePurchase(AcknowledgePurchaseParams p0, IAcknowledgePurchaseResponseListener p1)
    {
        Acknowledged.Add(p0.PurchaseToken);
        p1.OnAcknowledgePurchaseResponse(CreateResult(AcknowledgeResult));
    }

    public override void Consume(ConsumeParams p0, IConsumeResponseListener p1)
    {
        var isOwned = Purchases.RemoveAll(purchase => purchase.Contains($"\"{p0.PurchaseToken}\"")) > 0;
        p1.OnConsumeResponse(CreateResult(isOwned ? BillingResponseCode.Ok : BillingResponseCode.ItemNotOwned), p0.PurchaseToken);
    }

    public override BillingResult IsFeatureSupported(string p0) => throw new NotSupportedException();

    public override void CreateAlternativeBillingOnlyReportingDetailsAsync(IAlternativeBillingOnlyReportingDetailsListener p0) => throw new NotSupportedException();

    public override void CreateBillingProgramReportingDetailsAsync(BillingProgramReportingDetailsParams p0, IBillingProgramReportingDetailsListener p1) => throw new NotSupportedException();

    [Obsolete("Google's own is obsolete too.")]
    public override void CreateExternalOfferReportingDetailsAsync(IExternalOfferReportingDetailsListener p0) => throw new NotSupportedException();

    public override void GetBillingChoiceInfoAsync(GetBillingChoiceInfoParams p0, IBillingChoiceInfoResponseListener p1) => throw new NotSupportedException();

    public override void GetBillingConfigAsync(GetBillingConfigParams p0, IBillingConfigResponseListener p1) => throw new NotSupportedException();

    public override void IsAlternativeBillingOnlyAvailableAsync(IAlternativeBillingOnlyAvailabilityListener p0) => throw new NotSupportedException();

    public override void IsBillingProgramAvailableAsync(int p0, IBillingProgramAvailabilityListener p1) => throw new NotSupportedException();

    [Obsolete("Google's own is obsolete too.")]
    public override void IsExternalOfferAvailableAsync(IExternalOfferAvailabilityListener p0) => throw new NotSupportedException();

    public override void LaunchExternalLink(Activity p0, LaunchExternalLinkParams p1, ILaunchExternalLinkResponseListener p2) => throw new NotSupportedException();

    public override BillingResult ShowAlternativeBillingOnlyInformationDialog(Activity p0, IAlternativeBillingOnlyInformationDialogListener p1) => throw new NotSupportedException();

    public override void ShowBillingProgramInformationDialog(Activity p0, BillingProgramInformationDialogParams p1, IBillingProgramInformationDialogListener p2) => throw new NotSupportedException();

    [Obsolete("Google's own is obsolete too.")]
    public override BillingResult ShowExternalOfferInformationDialog(Activity p0, IExternalOfferInformationDialogListener p1) => throw new NotSupportedException();

    public override BillingResult ShowInAppMessages(Activity p0, InAppMessageParams p1, IInAppMessageResponseListener p2) => throw new NotSupportedException();

    private static Purchase CreatePurchase(string json)
    {
        return new Purchase(json, "signature");
    }

    // Its constructor isn't public, but JNI finds it.
    private static ProductDetails CreateDetails(string json)
    {
        var type = JNIEnv.FindClass("com/android/billingclient/api/ProductDetails");
        var constructor = JNIEnv.GetMethodID(type, "<init>", "(Ljava/lang/String;)V");
        using var text = new Java.Lang.String(json);
        return Java.Lang.Object.GetObject<ProductDetails>(JNIEnv.NewObject(type, constructor, new JValue(text)), JniHandleOwnership.TransferLocalRef)!;
    }
}
