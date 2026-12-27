using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>
/// The watch's health data: permissions, live workouts and the heart rate. HealthKit on watchOS, Health Services on Wear OS.
/// </summary>
/// <remarks>Kebechet.Maui.Health's service shape and types (Kebechet.Types.Health), for what a watch does.</remarks>
public interface IHealthService
{
    /// <summary>Whether this device has the watch's health service: Health Services on Wear OS, HealthKit on watchOS.</summary>
    bool IsSupported { get; }

    /// <summary>Workouts.</summary>
    IHealthWorkoutService Activity { get; }

    /// <summary>The heart rate without a workout.</summary>
    IHeartRateService HeartRate { get; }

    /// <summary>What the user did today, such as the steps.</summary>
    IDailyTotalsService Today { get; }

    /// <summary>Asks the user to allow health data.</summary>
    /// <remarks>For HealthDataType.ExerciseSession, HeartRate, ActiveCaloriesBurned and Steps.</remarks>
    /// <param name="healthPermissions">What the app wants to read or write.</param>
    /// <param name="canRequestBackgroundReadPermission">
    /// Wear OS asks separately whether the app may read the heart rate while it isn't open and no workout runs. The project
    /// sets WatchiousHealthInBackground for it.
    /// </param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>What the user answered.</returns>
    /// <exception cref="HealthDataTypeNotSupportedException">
    /// The watch or this package doesn't offer one of the types.
    /// </exception>
    Task<RequestPermissionResult> RequestPermissions(
        IList<HealthPermissionDto> healthPermissions,
        bool canRequestBackgroundReadPermission = false,
        CancellationToken cancellationToken = default);

    /// <summary>What the user allows, without asking them.</summary>
    /// <remarks>
    /// HealthKit never tells whether the app may read, so there a read is Undisclosed; Wear OS says Denied also for what the
    /// user was never asked.
    /// </remarks>
    /// <param name="permissions">What the app wants to know about.</param>
    /// <param name="cancellationToken">Stops the question to the watch.</param>
    /// <returns>The answer for each permission.</returns>
    Task<IList<HealthPermissionStatusResult>> GetPermissionStatuses(
        IList<HealthPermissionDto> permissions,
        CancellationToken cancellationToken = default);

    /// <summary>Opens the watch's settings page for the app, where the user can allow what they refused before.</summary>
    /// <returns>Whether it opened. watchOS has none that an app can open: OpenPermissionSettingsError.NotSupported.</returns>
    Result<OpenPermissionSettingsError> OpenPermissionSettings();

    /// <summary>Asks the user to allow what the app reads and saves in Health, all in one question. Only on an Apple Watch.</summary>
    /// <remarks>
    /// The methods below ask by themselves, but each for its own type only. HealthKit asks about each type once and never tells whether
    /// the app may read.
    /// </remarks>
    /// <param name="dataTypes">The types that the app reads and saves, such as typeof(SleepDto) and typeof(MindfulSessionWriteData).</param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>Whether the app may save all that it asked to save. True when it asked only to read.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer one of the types.</exception>
    Task<bool> RequestPermissions(IReadOnlyCollection<Type> dataTypes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads what the Apple Watch has recorded: StepsDto, ActiveCaloriesBurnedDto, HeartRateDto, RestingHeartRateDto, HeartRateVariabilityDto,
    /// OxygenSaturationDto, Vo2MaxDto, HydrationDto, SleepDto, MindfulSessionDto, StateOfMindDto or ActivityRingsDto.
    /// </summary>
    /// <remarks>
    /// ⚠️ The watch keeps only the last days (<see cref="GetEarliestAccessibleDateTime{TDto}"/>). ⚠️ The watch and the iPhone both record the
    /// steps, so add them up with <see cref="GetAggregatedHealthData{TDto}"/>, which counts each only once.
    /// </remarks>
    /// <typeparam name="TDto">What to read.</typeparam>
    /// <param name="timeRange">When the records began.</param>
    /// <param name="shouldCheckPermissions">
    /// Asks the user first, once for each type. Pass false for a read that nobody waits for: without an answer of the user it then fails with
    /// ReadHealthDataError.PermissionDenied.
    /// </param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The records, the oldest first. ⚠️ None as well when the user refused: HealthKit doesn't tell.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<HealthDataReadResult<TDto>> GetHealthData<TDto>(
        HealthTimeRange timeRange,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase;

    /// <summary>
    /// The sum of the steps, the active energy or the water in a time, or the average of the heart rate, the resting heart rate, the oxygen
    /// saturation or the VO2 max.
    /// </summary>
    /// <typeparam name="TDto">What to add up.</typeparam>
    /// <param name="timeRange">When the records began.</param>
    /// <param name="shouldCheckPermissions">As for <see cref="GetHealthData{TDto}"/>.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The value, or null in it when Health has none for the time.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<AggregatedReadResult> GetAggregatedHealthData<TDto>(
        HealthTimeRange timeRange,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase;

    /// <summary>As <see cref="GetAggregatedHealthData{TDto}"/>, for each part of the time, such as each hour.</summary>
    /// <typeparam name="TDto">What to add up.</typeparam>
    /// <param name="timeRange">The whole time.</param>
    /// <param name="interval">How long a part is.</param>
    /// <param name="timeZone">The first part begins at midnight there, on the day of the start.</param>
    /// <param name="shouldCheckPermissions">As for <see cref="GetHealthData{TDto}"/>.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The parts for which Health has something.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<AggregatedIntervalReadResult> GetAggregatedHealthDataByInterval<TDto>(
        HealthTimeRange timeRange,
        TimeSpan interval,
        TimeZoneInfo timeZone,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase;

    /// <summary>As <see cref="GetAggregatedHealthData{TDto}"/>, for each day, week, month or year.</summary>
    /// <typeparam name="TDto">What to add up.</typeparam>
    /// <param name="timeRange">The whole time.</param>
    /// <param name="unit">What a part is.</param>
    /// <param name="count">How many of them a part has.</param>
    /// <param name="timeZone">The first part begins at midnight there, on the day of the start.</param>
    /// <param name="shouldCheckPermissions">As for <see cref="GetHealthData{TDto}"/>.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The parts for which Health has something.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<AggregatedIntervalReadResult> GetAggregatedHealthDataByCalendarPeriod<TDto>(
        HealthTimeRange timeRange,
        CalendarUnit unit,
        int count,
        TimeZoneInfo timeZone,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase;

    /// <summary>Saves a MindfulSessionWriteData, a HydrationWriteData or a StateOfMindWriteData in Health, on an Apple Watch.</summary>
    /// <typeparam name="TDto">What to save.</typeparam>
    /// <param name="item">What to save.</param>
    /// <param name="shouldCheckPermissions">Asks the user first, once for each type.</param>
    /// <param name="cancellationToken">Stops waiting for the user's answer.</param>
    /// <returns>The record's id, or why Health hasn't saved it.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<WriteHealthDataResult> WriteHealthData<TDto>(
        TDto item,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : IHealthWritable;

    /// <summary>Saves several at once: all of them or, when it fails, none.</summary>
    /// <typeparam name="TDto">What to save.</typeparam>
    /// <param name="items">What to save.</param>
    /// <param name="shouldCheckPermissions">Asks the user first, once for each type.</param>
    /// <param name="cancellationToken">Stops waiting for the user's answer.</param>
    /// <returns>The records' ids in the same order, or why Health hasn't saved them.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<WriteHealthDataResult> WriteHealthData<TDto>(
        IList<TDto> items,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : IHealthWritable;

    /// <summary>
    /// From when on the app can read a type: an Apple Watch keeps only the last days, and the user can allow an app only what is newer than a date.
    /// </summary>
    /// <typeparam name="TDto">What the app reads.</typeparam>
    /// <returns>The time in UTC.</returns>
    /// <exception cref="FeatureNotSupportedException">The app runs on Wear OS, where only the phone keeps health records.</exception>
    /// <exception cref="NotSupportedException">The package doesn't offer the type.</exception>
    Task<DateTime> GetEarliestAccessibleDateTime<TDto>()
        where TDto : HealthMetricBase;
}

/// <summary>Records workouts, one at a time, and tells what the watch measures during them.</summary>
public interface IHealthWorkoutService
{
    /// <summary>
    /// Asks the user for what WorkoutOptions.RecordRoute needs beyond the workout itself: the location, and on an Apple Watch
    /// also that the app may save routes in Health.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>
    /// False when the user refuses the precise location; asked again, the watch may answer without showing anything.
    /// </returns>
    /// <exception cref="InvalidOperationException">The project doesn't set WatchiousWorkoutRoutes.</exception>
    Task<bool> RequestRoutePermission(CancellationToken cancellationToken = default);

    /// <summary>Where the user has been in the running workout, for a page that opens during it.</summary>
    /// <returns>The positions, the oldest first. Empty when none runs or records its route.</returns>
    Task<IReadOnlyList<Location>> GetRoute();

    /// <summary>What the running workout has measured so far, for a page that opens during it.</summary>
    /// <returns>The values, or null when none runs.</returns>
    Task<WorkoutMetrics?> GetMetrics();

    /// <summary>Ends a lap of the running workout and begins the next: for a round, an interval or a set.</summary>
    /// <remarks>An Apple Watch keeps each in Health too, as a segment of the workout.</remarks>
    /// <returns>The lap that has just ended.</returns>
    /// <exception cref="InvalidOperationException">No workout runs.</exception>
    Task<WorkoutLap> MarkLap();

    /// <summary>The laps of the running workout that have ended, for a page that opens during it.</summary>
    /// <returns>The laps, the first one first. Empty when none runs.</returns>
    Task<IReadOnlyList<WorkoutLap>> GetLaps();

    /// <summary>Which workouts this watch can record, and what it measures during each.</summary>
    /// <returns>The answer of the watch.</returns>
    Task<WorkoutCapabilities> GetCapabilities();

    /// <summary>The running or paused workout.</summary>
    /// <returns>The workout, or null when none runs.</returns>
    Task<WorkoutSession?> GetActive();

    /// <summary>Whether a workout runs that isn't paused.</summary>
    /// <returns>True when one does.</returns>
    Task<bool> IsRunning();

    /// <summary>Whether the workout is paused.</summary>
    /// <returns>True when it is.</returns>
    Task<bool> IsPaused();

    /// <summary>Starts a workout.</summary>
    /// <param name="activityType">What the user does. A swim needs WorkoutOptions.Swim.</param>
    /// <param name="title">The workout's name, which its WorkoutDto has at the end.</param>
    /// <param name="options">How it starts. WorkoutOptions.Default without them.</param>
    /// <returns>A task that ends once the workout runs.</returns>
    /// <exception cref="WorkoutStartException">
    /// The watch refuses: an activity type it doesn't have, a missing permission, or another app's running workout
    /// (WorkoutOptions.ReplaceOtherAppsWorkout).
    /// </exception>
    Task Start(ActivityType activityType, string? title = null, WorkoutOptions? options = null);

    /// <summary>Pauses the workout.</summary>
    /// <returns>A task that completes when the watch says that the workout is paused.</returns>
    Task Pause();

    /// <summary>Goes on with a paused workout.</summary>
    /// <returns>A task that completes when the watch says that the workout runs again.</returns>
    Task Resume();

    /// <summary>Ends the workout.</summary>
    /// <returns>
    /// The finished workout, with the heart rate statistics the watch measured. Null when none runs, also when the watch ended
    /// it itself: that one comes with WorkoutEnded.
    /// </returns>
    Task<WorkoutDto?> End();

    /// <summary>A workout has ended: through End, or because the watch ended it, which can happen at any time.</summary>
    /// <remarks>
    /// One that the watch ended while nobody listened comes as soon as someone does. For an app that saves its workouts
    /// IWorkoutHandler is the better place, since it runs without a page too. Raised on any thread, as is StateChanged.
    /// </remarks>
    event EventHandler<WorkoutEndedEventArgs>? WorkoutEnded;

    /// <summary>
    /// The workout started, was paused or runs again: through this service or by the watch itself, such as when the user
    /// presses both buttons of an Apple Watch.
    /// </summary>
    event EventHandler<WorkoutSession>? StateChanged;

    /// <summary>
    /// Everything that the workout has measured so far, each time the watch measured something: about every second or few.
    /// Raised on any thread, like HeartRateReceived.
    /// </summary>
    event EventHandler<WorkoutMetrics>? MetricsReceived;

    /// <summary>
    /// MarkLap ended a lap. The last one ends with the workout, and comes only in WorkoutEndedEventArgs.Laps. Raised on any thread, like
    /// HeartRateReceived.
    /// </summary>
    event EventHandler<WorkoutLap>? LapEnded;

    /// <summary>The user has reached one of WorkoutOptions.Goals. Raised on any thread, like HeartRateReceived.</summary>
    event EventHandler<WorkoutGoalReached>? GoalReached;

    /// <summary>Where the user is, about once a second while a workout with WorkoutOptions.RecordRoute runs.</summary>
    /// <remarks>
    /// The first one takes a while, until the watch has found its position. With the screen off a Wear OS watch sends many at
    /// once. Raised on any thread, like HeartRateReceived.
    /// </remarks>
    event EventHandler<Location>? LocationReceived;

    /// <summary>The watch's own: heart rate while a workout runs, about every second or few.</summary>
    /// <remarks>
    /// Raised on any thread: the main thread on Wear OS, a background one on watchOS. Subscribers unsubscribe when they are
    /// disposed.
    /// </remarks>
    event EventHandler<HeartRateDto>? HeartRateReceived;
}
