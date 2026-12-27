using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using Watchious.Essentials;

namespace Watchious.Health;

// The records of Health through the SwiftUI host (watchOS/HealthRecords.swift): each call gets a token, and its answer comes back as JSON.
internal sealed partial class HealthKitRecords : IHealthRecordsBackend
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string>> Pending = new();
    private static long _lastToken;

    public unsafe HealthKitRecords()
    {
        SetCallback(&OnAnswer);
    }

    public Task RequestPermissionAsync(
        IReadOnlyCollection<HealthRecordType> read,
        IReadOnlyCollection<HealthRecordType> write,
        CancellationToken cancellationToken)
    {
        return AskAsync(token => RequestAuthorization(ToBits(read), ToBits(write), token)).WaitAsync(cancellationToken);
    }

    public bool MaySave(HealthRecordType type)
    {
        return MaySaveType(type) != 0;
    }

    public async Task<IReadOnlyList<HealthSample>> ReadAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end)
    {
        var json = await AskAsync(token => Read(type, HealthRecordTypes.ToSeconds(start), HealthRecordTypes.ToSeconds(end), token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHealthSample) ?? [];
    }

    public async Task<IReadOnlyList<HealthSum>> SumUpAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end, HealthStep step)
    {
        var json = await AskAsync(token => SumUp(
            type, HealthRecordTypes.ToSeconds(start), HealthRecordTypes.ToSeconds(end), step.Months, step.Days, step.Seconds, token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHealthSum) ?? [];
    }

    public async Task<IReadOnlyList<string>> SaveAsync(IReadOnlyList<HealthSample> samples)
    {
        var saved = JsonSerializer.Serialize(samples, HealthRecordsJson.Default.IReadOnlyListHealthSample);
        var json = await AskAsync(token => Save(saved, token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListString) ?? [];
    }

    public async Task<DateTimeOffset> GetEarliestDateAsync(HealthRecordType type)
    {
        var json = await AskAsync(token => GetEarliestDate(type, token));
        var seconds = JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListDouble) ?? [];
        return HealthRecordTypes.ToTime(seconds[0]);
    }

    private static int ToBits(IEnumerable<HealthRecordType> types)
    {
        return types.Aggregate(0, (bits, type) => bits | 1 << (int)type);
    }

    private static Task<string> AskAsync(Action<long> ask)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[token] = completion;
        ask(token);
        return completion.Task;
    }

    // Exceptions must not escape into Swift.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnAnswer(long token, int error, byte* text)
    {
        if (!Pending.TryRemove(token, out var completion))
        {
            return;
        }

        var answer = Marshal.PtrToStringUTF8((nint)text) ?? "";
        if (error == 0)
        {
            completion.TrySetResult(answer);
            return;
        }

        var exception = new HealthKitException(error, answer);
        completion.TrySetException(exception.IsPermissionMissing
            ? new PermissionException($"The user hasn't allowed it, or wasn't asked. Ask with IHealthService.RequestPermissions. HealthKit: {answer}")
            : exception);
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_set_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged[Cdecl]<long, int, byte*, void> onAnswer);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_request_authorization")]
    private static partial void RequestAuthorization(int read, int share, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_may_save")]
    private static partial int MaySaveType(HealthRecordType type);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_read")]
    private static partial void Read(HealthRecordType type, double start, double end, long token);

    // The step is all 0 for one sum.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_sum_up")]
    private static partial void SumUp(HealthRecordType type, double start, double end, int months, int days, double seconds, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_save", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Save(string samples, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_earliest_date")]
    private static partial void GetEarliestDate(HealthRecordType type, long token);
}
