using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Watchious.InAppBilling;

// StoreKit 2 through the SwiftUI host (watchOS/InAppBilling.swift).
internal sealed partial class AppleStore : IStore
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string>> Questions = new();
    private static long _lastToken;
    // Static, as the native callback is.
    private static Action? _onPurchasesChanged;

    public unsafe void Start(Action onPurchasesChanged)
    {
        _onPurchasesChanged = onPurchasesChanged;
        Start(&OnAnswer);
    }

    public Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(CanMakePayments() != 0);
    }

    public async Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(ids.ToArray(), AppleStoreJsonContext.Default.StringArray);
        var answer = await AskAsync(token => ReadProducts(json, token), cancellationToken);
        return answer.GetProducts();
    }

    public async Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options)
    {
        var answer = await AskAsync(token => Buy(product.Id, options.AccountToken?.ToString() ?? "", token), CancellationToken.None);
        return new PurchaseResult(answer.Status, answer.GetPurchases().FirstOrDefault());
    }

    public async Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken)
    {
        var answer = await AskAsync(ReadPurchases, cancellationToken);
        return answer.GetPurchases();
    }

    public async Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken)
    {
        var answer = await AskAsync(Restore, cancellationToken);
        return answer.GetPurchases();
    }

    public Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken)
    {
        return AskAsync(token => Consume(purchase.OrderId ?? "", token), cancellationToken);
    }

    private static async Task<AppleStoreAnswer> AskAsync(Action<long> ask, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = Interlocked.Increment(ref _lastToken);
        var question = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Questions[token] = question;
        try
        {
            ask(token);
            var json = await question.Task.WaitAsync(cancellationToken);
            return AppleStoreAnswer.Read(json);
        }
        finally
        {
            Questions.TryRemove(token, out _);
        }
    }

    // The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnAnswer(long token, byte* json)
    {
        if (token == 0)
        {
            // InAppBillingService raises its event through WatchEvents, which catches what the app's handlers throw.
            _onPurchasesChanged?.Invoke();
            return;
        }

        if (Questions.TryGetValue(token, out var question))
        {
            question.TrySetResult(Marshal.PtrToStringUTF8((nint)json) ?? "");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_store_start")]
    private static unsafe partial void Start(delegate* unmanaged<long, byte*, void> onAnswer);

    [LibraryImport("__Internal", EntryPoint = "watchious_store_can_make_payments")]
    private static partial int CanMakePayments();

    [LibraryImport("__Internal", EntryPoint = "watchious_store_products", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void ReadProducts(string ids, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_store_buy", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Buy(string id, string account, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_store_purchases")]
    private static partial void ReadPurchases(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_store_restore")]
    private static partial void Restore(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_store_consume", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Consume(string transaction, long token);
}
