using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Extensions;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

// Reading and saving what the watch keeps, with Kebechet.Maui.Health's methods and results: IHealthService's part of it.
internal sealed class HealthRecordsService(IHealthBackend backend)
{
    // Wear OS has none: Health Connect is on the phone.
    private IHealthRecordsBackend Records => backend.Records ?? throw new FeatureNotSupportedException(
        $"A watch with {backend.PlatformName} keeps no health records. The phone does: read and save them there.");

    public async Task<bool> RequestPermissionsAsync(IReadOnlyCollection<Type> dataTypes, CancellationToken cancellationToken)
    {
        var records = Records;
        var write = dataTypes.Where(HealthRecordTypes.IsWritable).Select(type => HealthRecordTypes.GetWritable(type).Type).ToHashSet();
        var read = dataTypes.Where(type => !HealthRecordTypes.IsWritable(type)).Select(type => HealthRecordTypes.GetReadable(type).Type).ToHashSet();
        if (!backend.IsSupported)
        {
            return false;
        }

        await records.RequestPermissionAsync(read, write, cancellationToken);
        return write.All(records.MaySave);
    }

    public async Task<HealthDataReadResult<TDto>> ReadAsync<TDto>(HealthTimeRange timeRange, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : HealthMetricBase
    {
        var records = Records;
        var readable = HealthRecordTypes.GetReadable(typeof(TDto));
        try
        {
            await PrepareReadAsync(records, readable, shouldCheckPermissions, cancellationToken);
            var samples = await records.ReadAsync(readable.Type, timeRange.StartTime, timeRange.EndTime).WaitAsync(cancellationToken);
            return new HealthDataReadResult<TDto> { Records = [.. samples.Select(sample => (TDto)readable.Create(sample, backend.DataSdk))] };
        }
        catch (Exception exception)
        {
            return new HealthDataReadResult<TDto> { Error = ToReadError(exception, cancellationToken), ErrorException = exception };
        }
    }

    public async Task<AggregatedReadResult> SumUpAsync<TDto>(HealthTimeRange timeRange, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : HealthMetricBase
    {
        var records = Records;
        var readable = HealthRecordTypes.GetSummable(typeof(TDto));
        try
        {
            await PrepareReadAsync(records, readable, shouldCheckPermissions, cancellationToken);
            var sums = await records.SumUpAsync(readable.Type, timeRange.StartTime, timeRange.EndTime, default).WaitAsync(cancellationToken);
            return new AggregatedReadResult { Aggregate = sums.Select(sum => ToResult(readable, sum, TimeZoneInfo.Local)).FirstOrDefault() };
        }
        catch (Exception exception)
        {
            return new AggregatedReadResult { Error = ToReadError(exception, cancellationToken), ErrorException = exception };
        }
    }

    // As in Kebechet.Maui.Health, whole days follow the calendar, and the first part begins with the day of the start.
    public Task<AggregatedIntervalReadResult> SumUpAsync<TDto>(
        HealthTimeRange timeRange, TimeSpan interval, TimeZoneInfo timeZone, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : HealthMetricBase
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        var step = interval.Ticks % TimeSpan.TicksPerDay == 0 ? new HealthStep(0, interval.Days, 0) : new HealthStep(0, 0, interval.TotalSeconds);
        return SumUpAsync<TDto>(timeRange, step, timeZone, shouldCheckPermissions, cancellationToken);
    }

    public Task<AggregatedIntervalReadResult> SumUpAsync<TDto>(
        HealthTimeRange timeRange, CalendarUnit unit, int count, TimeZoneInfo timeZone, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : HealthMetricBase
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var step = unit switch
        {
            CalendarUnit.Day => new HealthStep(0, count, 0),
            CalendarUnit.Week => new HealthStep(0, count * 7, 0),
            CalendarUnit.Month => new HealthStep(count, 0, 0),
            CalendarUnit.Year => new HealthStep(count * 12, 0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null),
        };
        return SumUpAsync<TDto>(timeRange, step, timeZone, shouldCheckPermissions, cancellationToken);
    }

    private async Task<AggregatedIntervalReadResult> SumUpAsync<TDto>(
        HealthTimeRange timeRange, HealthStep step, TimeZoneInfo timeZone, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : HealthMetricBase
    {
        var records = Records;
        var readable = HealthRecordTypes.GetSummable(typeof(TDto));
        try
        {
            await PrepareReadAsync(records, readable, shouldCheckPermissions, cancellationToken);
            var start = timeRange.StartTime.SnapToCalendarDayStart(timeZone);
            var sums = await records.SumUpAsync(readable.Type, start, timeRange.EndTime, step).WaitAsync(cancellationToken);
            return new AggregatedIntervalReadResult { Buckets = [.. sums.Select(sum => ToResult(readable, sum, timeZone))] };
        }
        catch (Exception exception)
        {
            return new AggregatedIntervalReadResult { Error = ToReadError(exception, cancellationToken), ErrorException = exception };
        }
    }

    public async Task<WriteHealthDataResult> SaveAsync<TDto>(IList<TDto> items, bool shouldCheckPermissions, CancellationToken cancellationToken)
        where TDto : IHealthWritable
    {
        var records = Records;
        var writable = HealthRecordTypes.GetWritable(typeof(TDto));
        if (!backend.IsSupported)
        {
            return new WriteHealthDataResult { Error = WriteHealthDataError.NotSupported };
        }

        try
        {
            var samples = items.Select(item => writable.Create(item)).ToList();
            if (samples.Count == 0)
            {
                return new WriteHealthDataResult();
            }

            if (shouldCheckPermissions)
            {
                await records.RequestPermissionAsync([], [writable.Type], cancellationToken);
            }

            var isAllowed = records.MaySave(writable.Type);
            return isAllowed
                ? new WriteHealthDataResult { RecordIds = await records.SaveAsync(samples) }
                : new WriteHealthDataResult { Error = WriteHealthDataError.PermissionDenied };
        }
        catch (Exception exception)
        {
            return new WriteHealthDataResult { Error = ToWriteError(exception, cancellationToken), ErrorException = exception };
        }
    }

    public async Task<DateTime> GetEarliestDateAsync<TDto>()
        where TDto : HealthMetricBase
    {
        var records = Records;
        var readable = HealthRecordTypes.GetReadable(typeof(TDto));
        var earliest = backend.IsSupported ? await records.GetEarliestDateAsync(readable.Type) : HealthTimeRange.MinSupportedStartUtc;
        return (earliest < HealthTimeRange.MinSupportedStartUtc ? HealthTimeRange.MinSupportedStartUtc : earliest).UtcDateTime;
    }

    private async Task PrepareReadAsync(
        IHealthRecordsBackend records, HealthRecordTypes.Readable readable, bool shouldCheckPermissions, CancellationToken cancellationToken)
    {
        if (!backend.IsSupported)
        {
            throw new FeatureNotSupportedException("This watch has no health data.");
        }

        if (shouldCheckPermissions)
        {
            await records.RequestPermissionAsync([readable.Type], [], cancellationToken);
        }
    }

    private AggregatedResult ToResult(HealthRecordTypes.Readable readable, HealthSum sum, TimeZoneInfo timeZone)
    {
        return new AggregatedResult
        {
            StartTime = HealthRecordTypes.ToTime(sum.Start, timeZone),
            EndTime = HealthRecordTypes.ToTime(sum.End, timeZone),
            Value = sum.Value,
            Unit = readable.Unit,
            DataType = readable.DataType ?? throw new InvalidOperationException($"{readable.Type} has no data type."),
            DataSdk = backend.DataSdk,
            DataOrigins = [.. sum.Origins],
        };
    }

    // Null for any other failure, as in Kebechet.Maui.Health: the exception tells it.
    private static ReadHealthDataError? ToReadError(Exception exception, CancellationToken cancellationToken)
    {
        return exception switch
        {
            OperationCanceledException when cancellationToken.IsCancellationRequested => ReadHealthDataError.Cancelled,
            FeatureNotSupportedException => ReadHealthDataError.SdkUnavailable,
            PermissionException => ReadHealthDataError.PermissionDenied,
            _ => null,
        };
    }

    private static WriteHealthDataError ToWriteError(Exception exception, CancellationToken cancellationToken)
    {
        return exception switch
        {
            OperationCanceledException when cancellationToken.IsCancellationRequested => WriteHealthDataError.Cancelled,
            ArgumentException => WriteHealthDataError.DtoConversionFailed,
            PermissionException => WriteHealthDataError.PermissionDenied,
            InvalidOperationException => WriteHealthDataError.PlatformWriteFailed,
            _ => WriteHealthDataError.UnexpectedException,
        };
    }
}
