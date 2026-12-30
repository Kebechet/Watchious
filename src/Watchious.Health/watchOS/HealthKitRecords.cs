using System.Runtime.InteropServices;
using System.Text.Json;
using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// The records of Health through the SwiftUI host (watchOS/HealthRecords.swift).
internal sealed partial class HealthKitRecords : IHealthRecordsBackend
{
    public Task RequestPermissionAsync(
        IReadOnlyCollection<HealthRecordType> read,
        IReadOnlyCollection<HealthRecordType> write,
        CancellationToken cancellationToken)
    {
        return HealthKitAnswers.AskAsync(token => RequestAuthorization(ToBits(read), ToBits(write), token)).WaitAsync(cancellationToken);
    }

    public HealthPermissionStatus GetSaveStatus(HealthRecordType type)
    {
        return HealthKitBackend.ToStatus(GetSharingStatus(type));
    }

    public async Task<IReadOnlyList<HealthSample>> ReadAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end)
    {
        var json = await HealthKitAnswers.AskAsync(token => Read(type, HealthRecordTypes.ToSeconds(start), HealthRecordTypes.ToSeconds(end), token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHealthSample) ?? [];
    }

    public async Task<IReadOnlyList<HealthSum>> SumUpAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end, HealthStep step)
    {
        var json = await HealthKitAnswers.AskAsync(token => SumUp(
            type, HealthRecordTypes.ToSeconds(start), HealthRecordTypes.ToSeconds(end), step.Months, step.Days, step.Seconds, token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHealthSum) ?? [];
    }

    public async Task<IReadOnlyList<string>> SaveAsync(IReadOnlyList<HealthSample> samples)
    {
        var saved = JsonSerializer.Serialize(samples, HealthRecordsJson.Default.IReadOnlyListHealthSample);
        var json = await HealthKitAnswers.AskAsync(token => Save(saved, token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListString) ?? [];
    }

    public async Task<DateTimeOffset> GetEarliestDateAsync(HealthRecordType type)
    {
        var json = await HealthKitAnswers.AskAsync(token => GetEarliestDate(type, token));
        var seconds = JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListDouble) ?? [];
        return HealthRecordTypes.ToTime(seconds[0]);
    }

    internal static int ToBits(IEnumerable<HealthRecordType> types)
    {
        return types.Aggregate(0, (bits, type) => bits | 1 << (int)type);
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_request_authorization")]
    private static partial void RequestAuthorization(int read, int share, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_records_sharing_status")]
    private static partial int GetSharingStatus(HealthRecordType type);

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
