using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

// Reading and saving what the watch keeps (IHealthService.GetHealthData and its siblings).
public class HealthRecordsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 14, 30, 0, TimeSpan.Zero);
    private static readonly HealthTimeRange Range = new() { StartTime = Start, EndTime = Start.AddDays(3) };

    private readonly FakeRecordsBackend _records = new();

    [Fact]
    public async Task WearOS_ThrowsForAll()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new FakeHealthBackend());
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act & Assert
        var exception = await Should.ThrowAsync<FeatureNotSupportedException>(() => health.GetHealthData<StepsDto>(Range, cancellationToken: cancellationToken));
        exception.Message.ShouldContain("Wear OS");
        await Should.ThrowAsync<FeatureNotSupportedException>(() => health.GetAggregatedHealthData<StepsDto>(Range, cancellationToken: cancellationToken));
        await Should.ThrowAsync<FeatureNotSupportedException>(
            () => health.GetAggregatedHealthDataByInterval<StepsDto>(Range, TimeSpan.FromHours(1), TimeZoneInfo.Utc, cancellationToken: cancellationToken));
        await Should.ThrowAsync<FeatureNotSupportedException>(
            () => health.GetAggregatedHealthDataByCalendarPeriod<StepsDto>(Range, CalendarUnit.Day, 1, TimeZoneInfo.Utc, cancellationToken: cancellationToken));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => health.WriteHealthData(Water(1), cancellationToken: cancellationToken));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => health.RequestPermissions([typeof(StepsDto)], cancellationToken));
        await Should.ThrowAsync<FeatureNotSupportedException>(() => health.GetEarliestAccessibleDateTime<StepsDto>());
    }

    [Fact]
    public async Task AnotherType_ThrowsAndNamesTheOffered()
    {
        // Arrange
        using var health = CreateHealth();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var read = await Should.ThrowAsync<NotSupportedException>(() => health.GetHealthData<WeightDto>(Range, cancellationToken: cancellationToken));
        var sum = await Should.ThrowAsync<NotSupportedException>(() => health.GetAggregatedHealthData<SleepDto>(Range, cancellationToken: cancellationToken));

        // Assert
        read.Message.ShouldContain("can't read WeightDto");
        read.Message.ShouldContain("SleepDto");
        sum.Message.ShouldContain("can't add up SleepDto");
        sum.Message.ShouldContain("StepsDto");
        sum.Message.ShouldNotContain("MindfulSessionDto");
        _records.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetHealthData_HasTheRecordsOfTheWatch()
    {
        // Arrange
        using var health = CreateHealth();
        _records.Samples =
        [
            new HealthSample
            {
                Type = HealthRecordType.Sleep, Id = "night", Start = Start.ToUnixTimeSeconds(), End = Start.AddMinutes(25).ToUnixTimeSeconds(),
                Kind = 4, Origin = "com.apple.health",
            },
        ];

        // Act
        var result = await health.GetHealthData<SleepDto>(Range, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var sleep = result.Records.ShouldHaveSingleItem();
        sleep.Id.ShouldBe("night");
        sleep.Stage.ShouldBe(SleepStage.Deep);
        sleep.StartTime.ShouldBe(Start);
        sleep.EndTime.ShouldBe(Start.AddMinutes(25));
        sleep.DataOrigin.ShouldBe("com.apple.health");
        _records.Calls.ShouldBe(["ask to read Sleep", "read Sleep"]);
    }

    [Theory]
    [InlineData(typeof(StepsDto))]
    [InlineData(typeof(ActiveCaloriesBurnedDto))]
    [InlineData(typeof(HeartRateDto))]
    [InlineData(typeof(RestingHeartRateDto))]
    [InlineData(typeof(HeartRateVariabilityDto))]
    [InlineData(typeof(OxygenSaturationDto))]
    [InlineData(typeof(Vo2MaxDto))]
    [InlineData(typeof(HydrationDto))]
    [InlineData(typeof(SleepDto))]
    [InlineData(typeof(MindfulSessionDto))]
    [InlineData(typeof(StateOfMindDto))]
    public void EachType_HasItsOwnRecord(Type type)
    {
        // Arrange
        var readable = HealthRecordTypes.GetReadable(type);
        var sample = new HealthSample { Type = readable.Type, Id = "1", Start = 10, End = 20, Value = 0.5, Kind = 1, Labels = [7], Associations = [18], Origin = "app" };

        // Act
        var record = readable.Create(sample, HealthDataSdk.AppleHealthKit);

        // Assert
        record.ShouldBeOfType(type);
        record.Id.ShouldBe("1");
        record.DataOrigin.ShouldBe("app");
        record.Timestamp.ToUnixTimeSeconds().ShouldBe(10);
        record.DataSdk.ShouldBe(HealthDataSdk.AppleHealthKit);
    }

    // As HealthRecords.swift writes them: without what is null.
    [Fact]
    public void Json_OfTheWatch_BecomesTheRecords()
    {
        // Arrange
        const string json = """
            [{"type":10,"id":"A","start":1.5,"end":1.5,"value":-0.25,"kind":2,"labels":[7,38],"associations":[18],"origin":"com.apple.Health"},
             {"type":11,"id":"","start":0,"end":0,"value":0,"kind":0,"labels":[],"associations":[],
              "rings":{"day":"2026-12-20","energy":312.5,"energyGoal":400,"exercise":21,"exerciseGoal":30,"stand":9,"isPaused":false}}]
            """;

        // Act
        var samples = JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHealthSample)!;
        var state = (StateOfMindDto)HealthRecordTypes.GetReadable(typeof(StateOfMindDto)).Create(samples[0], HealthDataSdk.AppleHealthKit);
        var rings = (ActivityRingsDto)HealthRecordTypes.GetReadable(typeof(ActivityRingsDto)).Create(samples[1], HealthDataSdk.AppleHealthKit);

        // Assert
        state.Kind.ShouldBe(StateOfMindKind.DailyMood);
        state.Valence.ShouldBe(-0.25);
        state.Labels.ShouldBe([StateOfMindLabel.Calm, StateOfMindLabel.Satisfied]);
        state.Associations.ShouldBe([StateOfMindAssociation.Weather]);
        rings.Day.ShouldBe(new DateOnly(2026, 12, 20));
        rings.EnergyBurned.ShouldBe(312.5);
        rings.EnergyBurnedGoal.ShouldBe(400);
        rings.MoveMinutes.ShouldBeNull();
        rings.ExerciseMinutes.ShouldBe(21);
        rings.StandHours.ShouldBe(9);
        rings.StandHoursGoal.ShouldBeNull();
    }

    // HealthRecords.swift can't read a sample in which a property is missing.
    [Fact]
    public void Json_ForTheWatch_HasEveryProperty()
    {
        // Arrange
        var sample = HealthRecordTypes.GetWritable(typeof(MindfulSessionWriteData)).Create(Session(minutes: 1));

        // Act
        var json = JsonSerializer.Serialize([sample], HealthRecordsJson.Default.IReadOnlyListHealthSample);

        // Assert
        using var document = JsonDocument.Parse(json);
        var names = document.RootElement[0].EnumerateObject().Select(property => property.Name);
        names.ShouldBe(["type", "id", "start", "end", "value", "kind", "labels", "associations", "workoutId", "origin", "rings"], ignoreOrder: true);
    }

    [Fact]
    public async Task GetHealthData_WithoutAskingTheUser_TellsThatThePermissionIsMissing()
    {
        // Arrange
        using var health = CreateHealth();
        _records.Error = new PermissionException("not asked");

        // Act
        var result = await health.GetHealthData<StepsDto>(Range, shouldCheckPermissions: false, TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(ReadHealthDataError.PermissionDenied);
        result.ErrorException!.Message.ShouldBe("not asked");
        result.Records.ShouldBeEmpty();
        _records.Calls.ShouldBe(["read Steps"]);
    }

    [Fact]
    public async Task GetHealthData_CancelledWhileTheUserIsAsked_TellsIt()
    {
        // Arrange
        using var health = CreateHealth();
        using var cancellation = new CancellationTokenSource();
        _records.Answer = new TaskCompletionSource();

        // Act
        var reading = health.GetHealthData<StepsDto>(Range, cancellationToken: cancellation.Token);
        await cancellation.CancelAsync();
        var result = await reading;

        // Assert
        result.Error.ShouldBe(ReadHealthDataError.Cancelled);
        _records.Calls.ShouldBe(["ask to read Steps"]);
    }

    [Fact]
    public async Task GetHealthData_WhenTheWatchFails_HasTheException()
    {
        // Arrange
        using var health = CreateHealth();
        _records.Error = new InvalidOperationException("the database is locked");

        // Act
        var result = await health.GetHealthData<StepsDto>(Range, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsError.ShouldBeTrue();
        result.Error.ShouldBeNull();
        result.ErrorException!.Message.ShouldBe("the database is locked");
    }

    [Fact]
    public async Task GetAggregatedHealthData_IsOneSum()
    {
        // Arrange
        using var health = CreateHealth();
        _records.Sums = [new HealthSum(Start.ToUnixTimeSeconds(), Start.AddDays(3).ToUnixTimeSeconds(), 12_345, ["watch", "phone"])];

        // Act
        var result = await health.GetAggregatedHealthData<StepsDto>(Range, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Aggregate!.Value.ShouldBe(12_345);
        result.Aggregate.DataType.ShouldBe(HealthDataType.Steps);
        result.Aggregate.Unit.ShouldBeNull();
        result.Aggregate.StartTime.ShouldBe(Start);
        result.Aggregate.DataOrigins.ShouldBe(["watch", "phone"]);
        _records.LastStep.ShouldBe(default);
        _records.LastStart.ShouldBe(Start);
    }

    [Fact]
    public async Task GetAggregatedHealthData_WithoutAnyRecord_IsNull()
    {
        // Arrange
        using var health = CreateHealth();

        // Act
        var result = await health.GetAggregatedHealthData<HeartRateDto>(Range, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Aggregate.ShouldBeNull();
    }

    // The parts begin at the midnight before the start, in the time zone that the app gives.
    [Fact]
    public async Task GetAggregatedHealthDataByInterval_BeginsAtMidnight()
    {
        // Arrange
        using var health = CreateHealth();
        var timeZone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), null, null);
        var midnight = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.FromHours(2));
        _records.Sums = [new HealthSum(midnight.ToUnixTimeSeconds(), midnight.AddMinutes(30).ToUnixTimeSeconds(), 61, [])];

        // Act
        var result = await health.GetAggregatedHealthDataByInterval<HeartRateDto>(
            Range, TimeSpan.FromMinutes(30), timeZone, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        _records.LastStart.ShouldBe(midnight);
        _records.LastStep.ShouldBe(new HealthStep(0, 0, 1800));
        var part = result.Buckets.ShouldHaveSingleItem();
        part.StartTime.ShouldBe(midnight);
        part.StartTime.Offset.ShouldBe(TimeSpan.FromHours(2));
        part.Unit.ShouldBe("BPM");
    }

    [Theory]
    [InlineData(CalendarUnit.Day, 1, 0, 1)]
    [InlineData(CalendarUnit.Week, 2, 0, 14)]
    [InlineData(CalendarUnit.Month, 1, 1, 0)]
    [InlineData(CalendarUnit.Year, 1, 12, 0)]
    public async Task GetAggregatedHealthDataByCalendarPeriod_FollowsTheCalendar(CalendarUnit unit, int count, int months, int days)
    {
        // Arrange
        using var health = CreateHealth();

        // Act
        await health.GetAggregatedHealthDataByCalendarPeriod<StepsDto>(
            Range, unit, count, TimeZoneInfo.Utc, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        _records.LastStep.ShouldBe(new HealthStep(months, days, 0));
    }

    [Fact]
    public async Task WholeDays_OfAnInterval_FollowTheCalendarToo()
    {
        // Arrange
        using var health = CreateHealth();

        // Act
        await health.GetAggregatedHealthDataByInterval<StepsDto>(
            Range, TimeSpan.FromDays(1), TimeZoneInfo.Utc, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        _records.LastStep.ShouldBe(new HealthStep(0, 1, 0));
    }

    [Fact]
    public async Task WriteHealthData_AsksAndSaves()
    {
        // Arrange
        using var health = CreateHealth();

        // Act
        var result = await health.WriteHealthData(Session(minutes: 1), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.RecordIds.ShouldBe(["id 0"]);
        _records.Calls.ShouldBe(["ask to save MindfulSession", "save MindfulSession"]);
        var saved = _records.Saved.ShouldHaveSingleItem();
        saved.Start.ShouldBe(Start.ToUnixTimeSeconds());
        saved.End.ShouldBe(Start.AddMinutes(1).ToUnixTimeSeconds());
    }

    [Fact]
    public async Task WriteHealthData_OfAStateOfMind_HasAllOfIt()
    {
        // Arrange
        using var health = CreateHealth();
        var state = new StateOfMindWriteData
        {
            Timestamp = Start, Valence = 0.75, Kind = StateOfMindKind.DailyMood,
            Labels = [StateOfMindLabel.Calm, StateOfMindLabel.Proud, StateOfMindLabel.Calm],
            Associations = [StateOfMindAssociation.Family],
        };

        // Act
        await health.WriteHealthData(state, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var saved = _records.Saved.ShouldHaveSingleItem();
        saved.Value.ShouldBe(0.75);
        saved.Kind.ShouldBe(2);
        saved.Labels.ShouldBe([7, 25]);
        saved.Associations.ShouldBe([5]);
    }

    [Fact]
    public async Task WriteHealthData_ThatTheUserRefused_SavesNothing()
    {
        // Arrange
        using var health = CreateHealth();
        _records.IsSavingAllowed = false;

        // Act
        var result = await health.WriteHealthData(Water(0.25), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(WriteHealthDataError.PermissionDenied);
        _records.Saved.ShouldBeEmpty();
    }

    // HealthKit ends an app that gives it such values.
    [Fact]
    public async Task WriteHealthData_WithImpossibleValues_SavesNothing()
    {
        // Arrange
        using var health = CreateHealth();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var results = new[]
        {
            await health.WriteHealthData([Water(0.25), Water(-1)], cancellationToken: cancellationToken),
            await health.WriteHealthData(Water(double.NaN), cancellationToken: cancellationToken),
            await health.WriteHealthData(Session(minutes: -1), cancellationToken: cancellationToken),
            await health.WriteHealthData(new StateOfMindWriteData { Timestamp = Start, Valence = 1.1 }, cancellationToken: cancellationToken),
        };

        // Assert
        results.ShouldAllBe(result => result.Error == WriteHealthDataError.DtoConversionFailed && result.ErrorException is ArgumentException);
        _records.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task WriteHealthData_WhenTheWatchFails_TellsIt()
    {
        // Arrange
        using var health = CreateHealth();
        _records.Error = new InvalidOperationException("the database is locked");

        // Act
        var result = await health.WriteHealthData(Water(0.25), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(WriteHealthDataError.PlatformWriteFailed);
        result.ErrorException!.Message.ShouldBe("the database is locked");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestPermissions_AsksForAllAtOnce(bool isSavingAllowed)
    {
        // Arrange
        using var health = CreateHealth();
        _records.IsSavingAllowed = isSavingAllowed;

        // Act
        var isAllowed = await health.RequestPermissions(
            [typeof(SleepDto), typeof(StepsDto), typeof(MindfulSessionWriteData)], TestContext.Current.CancellationToken);

        // Assert
        isAllowed.ShouldBe(isSavingAllowed);
        _records.Calls.ShouldBe(["ask to read Sleep, Steps and to save MindfulSession"]);
    }

    [Fact]
    public async Task GetEarliestAccessibleDateTime_IsADateThatHealthTimeRangeTakes()
    {
        // Arrange
        using var health = CreateHealth();
        _records.EarliestDate = DateTimeOffset.MinValue;

        // Act
        var earliest = await health.GetEarliestAccessibleDateTime<SleepDto>();

        // Assert
        earliest.ShouldBe(HealthTimeRange.MinSupportedStartUtc.UtcDateTime);
        earliest.Kind.ShouldBe(DateTimeKind.Utc);
    }

    private HealthService CreateHealth()
    {
        return HealthTests.CreateHealth(new FakeHealthBackend { Records = _records });
    }

    private static HydrationWriteData Water(double liters)
    {
        return new HydrationWriteData { Timestamp = Start, Volume = liters };
    }

    private static MindfulSessionWriteData Session(int minutes)
    {
        return new MindfulSessionWriteData { StartTime = Start, EndTime = Start.AddMinutes(minutes) };
    }

    internal sealed class FakeRecordsBackend : IHealthRecordsBackend
    {
        public List<string> Calls { get; } = [];

        public List<HealthSample> Saved { get; } = [];

        public IReadOnlyList<HealthSample> Samples { get; set; } = [];

        public IReadOnlyList<HealthSum> Sums { get; set; } = [];

        public Exception? Error { get; set; }

        public bool IsSavingAllowed { get; set; } = true;

        public DateTimeOffset EarliestDate { get; set; }

        public DateTimeOffset LastStart { get; private set; }

        public HealthStep LastStep { get; private set; }

        // The user's answer, for a test in which it takes a while.
        public TaskCompletionSource? Answer { get; set; }

        public Task RequestPermissionAsync(
            IReadOnlyCollection<HealthRecordType> read, IReadOnlyCollection<HealthRecordType> write, CancellationToken cancellationToken)
        {
            string[] parts = [read.Count > 0 ? $"to read {string.Join(", ", read)}" : "", write.Count > 0 ? $"to save {string.Join(", ", write)}" : ""];
            Calls.Add($"ask {string.Join(" and ", parts.Where(part => part.Length > 0))}");
            return Answer?.Task.WaitAsync(cancellationToken) ?? Task.CompletedTask;
        }

        public bool MaySave(HealthRecordType type)
        {
            return IsSavingAllowed;
        }

        public Task<IReadOnlyList<HealthSample>> ReadAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end)
        {
            Calls.Add($"read {type}");
            return Error is null ? Task.FromResult(Samples) : Task.FromException<IReadOnlyList<HealthSample>>(Error);
        }

        public Task<IReadOnlyList<HealthSum>> SumUpAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end, HealthStep step)
        {
            (LastStart, LastStep) = (start, step);
            return Task.FromResult(Sums);
        }

        public Task<IReadOnlyList<string>> SaveAsync(IReadOnlyList<HealthSample> samples)
        {
            Calls.Add($"save {string.Join(", ", samples.Select(sample => sample.Type))}");
            if (Error is not null)
            {
                return Task.FromException<IReadOnlyList<string>>(Error);
            }

            Saved.AddRange(samples);
            return Task.FromResult<IReadOnlyList<string>>([.. samples.Select((_, index) => $"id {index}")]);
        }

        public Task<DateTimeOffset> GetEarliestDateAsync(HealthRecordType type)
        {
            return Task.FromResult(EarliestDate);
        }
    }
}
