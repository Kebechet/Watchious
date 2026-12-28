using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Hosting;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class ComplicationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    // ComplicationAnswerTest.java, GlancePictures.swift and PreviewGlanceTests.cs read the file.
    [Fact]
    public async Task WhatTheWatchesRead_IsTheRecordedOne()
    {
        // Arrange
        ComplicationEntry[] entries =
        [
            new("6.2k"),
            new("6.2k")
            {
                Start = Now.AddMinutes(1),
                Title = "Steps",
                LongText = "6,240 of 10,000 steps",
                Icon = Icon.Walk,
                Value = 6240,
                Through = 10_000,
                Description = "6,240 steps",
                Route = "/steps/6240",
            },
            new(GlanceText.Countdown(Now.AddMinutes(-1)))
            {
                Start = Now.AddMinutes(2),
                Title = "Break",
                LongText = GlanceText.Countdown(Now.AddMinutes(-1), "Back in {0}"),
                Icon = Icon.Timer,
                AppleSymbol = "cup.and.saucer.fill",
                MaterialIcon = "FreeBreakfast",
            },
            new("21°")
            {
                Start = Now.AddMinutes(3),
                Title = "Žilina",
                LongText = "Slnečno, večer dážď a silný vietor",
                Image = "logo",
                Icon = Icon.Sun,
                Value = 21,
                From = -10,
                Through = 35,
            },
        ];

        // Act and assert
        await GlanceFakes.CompareWithRecordedAsync("complications.json", ComplicationData.Create("1.0 (1) en-US", entries, Now).ToJson());
    }

    [Fact]
    public void Entries_AreTheCurrentOneAndTheLaterOnes()
    {
        // Arrange
        ComplicationEntry[] entries =
        [
            new("later") { Start = Now.AddHours(2) },
            new("past") { Start = Now.AddHours(-2) },
            new("soon") { Start = Now.AddHours(1) },
            new("current") { Start = Now },
            new("first"),
        ];

        // Act
        var data = ComplicationData.Create("stamp", entries, Now);

        // Assert
        data.Entries.Select(entry => entry.Text.Text).ShouldBe(["current", "soon", "later"]);
    }

    [Fact]
    public void Entries_ThatAllStartLater_AreAllKept()
    {
        // Act
        var data = ComplicationData.Create("stamp", [new("soon") { Start = Now.AddHours(1) }], Now);

        // Assert
        data.Entries.Single().Start.ShouldBe(Now.AddHours(1).ToUnixTimeMilliseconds());
    }

    [Theory]
    [InlineData("soon")]
    [InlineData("{0} of {0}")]
    public void TimeText_NeedsOnePlaceForTheTime(string format)
    {
        // Act and assert
        Should.Throw<ArgumentException>(() => GlanceText.Countdown(Now, format)).Message.ShouldContain($"The format \"{format}\" needs {{0}} once");
        Should.Throw<ArgumentException>(() => GlanceText.Elapsed(Now, format));
    }

    [Fact]
    public async Task Update_GivesTheWatchTheProvidersEntries()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(("steps", () => [new ComplicationEntry("12") { Route = "/steps" }]));
        using var complications = new Complications(services, watch, declarations: null);

        // Act
        await complications.UpdateAsync("steps", TestContext.Current.CancellationToken);

        // Assert
        var entry = ComplicationData.Read(watch.Shown["steps"])!.Entries.Single();
        entry.Text.Text.ShouldBe("12");
        entry.Route.ShouldBe("/steps");
    }

    [Fact]
    public async Task Inspector_GetsWhatTheWatchHas_AndWhatComesLater()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(("steps", () => [new ComplicationEntry("12")]), ("heart", () => [new ComplicationEntry("61")]));
        using var complications = new Complications(services, watch, ComplicationDeclaration.Read("steps:ShortText+LongText,heart:ShortText"));
        await complications.UpdateAsync("steps", TestContext.Current.CancellationToken);
        var later = new List<InspectedGlance>();

        // Act
        var stored = complications.Read().Single();
        complications.Listener = later.Add;
        await complications.UpdateAsync("heart", TestContext.Current.CancellationToken);

        // Assert
        stored.Id.ShouldBe("steps");
        stored.Types.ShouldBe(["ShortText", "LongText"]);
        stored.Data.ShouldBe(watch.Shown["steps"]);
        later.Single().Id.ShouldBe("heart");
        later.Single().Data.ShouldBe(watch.Shown["heart"]);
    }

    [Fact]
    public async Task Update_OfAnUnknownComplication_SaysWhatIsMissing()
    {
        // Arrange
        await using var services = CreateServices();
        using var complications = new Complications(services, new FakeGlanceSurface(), declarations: null);

        // Act
        var update = () => complications.UpdateAsync("steps", TestContext.Current.CancellationToken);

        // Assert
        (await update.ShouldThrowAsync<ArgumentException>()).Message.ShouldContain("The app has no complication \"steps\". Call builder.AddComplication<...>(\"steps\").");
    }

    [Theory]
    [InlineData("RangedValue", null, 1.0, "a Value, as the project gives it the type RangedValue or GoalProgress")]
    [InlineData("GoalProgress", null, 1.0, "a Value, as the project gives it the type RangedValue or GoalProgress")]
    [InlineData("RangedValue", 0.5, 0.0, "a Through that is greater than From")]
    [InlineData("RangedValue", double.NaN, 1.0, "a Value that is a number")]
    [InlineData("Icon", 0.5, 1.0, "an Icon, as the project gives it the type Icon")]
    public async Task EntryThatATypeCannotShow_IsRefused(string type, double? value, double through, string problem)
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(("steps", () => [new ComplicationEntry("12") { Value = value, Through = through }]));
        using var complications = new Complications(services, watch, ComplicationDeclaration.Read($"steps:ShortText+{type}"));

        // Act
        var update = () => complications.UpdateAsync("steps", TestContext.Current.CancellationToken);

        // Assert
        (await update.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain(problem);
        watch.Shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_AsksOnlyForWhatIsFromAnotherVersionOrLanguage()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var asked = new List<string>();
        await using var services = CreateServices(
            ("same", () => Ask(asked, "same")), ("new", () => Ask(asked, "new")), ("other", () => Ask(asked, "other")), ("broken", () => Ask(asked, "broken")));
        watch.Shown["same"] = $$"""{"stamp":"1.0 (1) {{CultureInfo.CurrentUICulture.Name}}","entries":[]}""";
        watch.Shown["other"] = """{"stamp":"0.9 (1) xx","entries":[]}""";
        watch.Shown["broken"] = "{";
        using var complications = new Complications(services, watch, declarations: null);

        // Act
        await complications.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 3);
        asked.Order().ShouldBe(["broken", "new", "other"]);
    }

    [Fact]
    public async Task Start_OfADebugBuild_AsksForAll()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var asked = new List<string>();
        await using var services = CreateServices(("same", () => Ask(asked, "same")));
        watch.Shown["same"] = $$"""{"stamp":"1.0 (1) {{CultureInfo.CurrentUICulture.Name}}","entries":[]}""";
        using var complications = new Complications(services, watch, declarations: null, updatesAllAtStart: true);

        // Act
        await complications.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 1);
        asked.ShouldBe(["same"]);
    }

    [Fact]
    public async Task Start_ReportsAProviderThatFails()
    {
        // Arrange
        var failures = new List<string>();
        await using var services = CreateServices(failures, ("steps", () => throw new InvalidOperationException("No steps.")));
        using var complications = new Complications(services, new FakeGlanceSurface(), declarations: null);

        // Act
        await complications.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await GlanceFakes.WaitUntilAsync(() => failures.Count == 1);
        failures.Single().ShouldBe("IComplicationProvider of steps: No steps.");
    }

    [Fact]
    public async Task End_OfTheApp_DuringAnUpdate_IsNoMistakeOfTheProvider()
    {
        // Arrange
        var failures = new List<string>();
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<IReadOnlyList<ComplicationEntry>>();
        await using var services = CreateServices(failures, new ComplicationRegistration("steps", _ => new Provider(() =>
        {
            asked.TrySetResult();
            return answer.Task;
        })));
        using var complications = new Complications(services, new FakeGlanceSurface(), declarations: null);
        await complications.StartAsync(TestContext.Current.CancellationToken);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Act
        await complications.StopAsync(TestContext.Current.CancellationToken);
        answer.SetException(new ObjectDisposedException("IServiceProvider"));

        // Assert
        await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);
        failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithoutAProviderForAComplicationOfTheProject_SaysWhatIsMissing()
    {
        // Arrange
        await using var services = CreateServices(("steps", () => []));
        using var complications = new Complications(services, new FakeGlanceSurface(), ComplicationDeclaration.Read("steps:ShortText,heart:Icon"));

        // Act
        var start = () => complications.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        (await start.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("Call builder.AddComplication<...>(\"heart\").");
    }

    [Fact]
    public async Task Updates_OfOneComplication_KeepTheirOrder()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var first = new TaskCompletionSource<IReadOnlyList<ComplicationEntry>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var answers = new Queue<Task<IReadOnlyList<ComplicationEntry>>>([first.Task, Task.FromResult<IReadOnlyList<ComplicationEntry>>([new("second")])]);
        await using var services = CreateServices(null, new ComplicationRegistration("steps", _ => new Provider(answers.Dequeue)));
        using var complications = new Complications(services, watch, declarations: null);

        // Act
        var firstUpdate = complications.UpdateAsync("steps", TestContext.Current.CancellationToken);
        var secondUpdate = complications.UpdateAsync("steps", TestContext.Current.CancellationToken);
        first.SetResult([new("first")]);
        await Task.WhenAll(firstUpdate, secondUpdate);

        // Assert
        watch.Updates.ShouldBe(2);
        ComplicationData.Read(watch.Shown["steps"])!.Entries.Single().Text.Text.ShouldBe("second");
    }

    [Fact]
    public void AddComplication_TwiceWithOneId_Fails()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();
        builder.AddComplication<StepsProvider>("steps");

        // Act and assert
        Should.Throw<ArgumentException>(() => builder.AddComplication<StepsProvider>("steps")).Message.ShouldContain("two complications with the id \"steps\"");
    }

    [Fact]
    public void Files_KeepWhatWasWrittenLast()
    {
        // Arrange
        var folder = Directory.CreateTempSubdirectory("watchious-complications-");
        try
        {
            var files = new GlanceFiles(Path.Combine(folder.FullName, "new", "folder"));
            var before = files.Read("steps");

            // Act
            files.Write("steps", "one");
            files.Write("steps", "two");

            // Assert
            before.ShouldBeNull();
            files.Read("steps").ShouldBe("two");
            Directory.GetFiles(folder.FullName, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ShouldBe(["steps.json"]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Sample_ShowsItsTapsOnTheWatchFace()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            ConfigureServices = services => services.AddSingleton<ISimulatedWatchFace>(watchFace),
        });

        // Act
        await watch.Find<Button>("+1").TapAsync();
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        await GlanceFakes.WaitUntilAsync(() => ReadShown()?.Text.Text == "2");
        var entry = ReadShown()!;
        entry.LongText!.Text.ShouldBe("2 of 20 taps");
        entry.Route.ShouldBe("/summary/2");

        ComplicationDataEntry? ReadShown()
        {
            return ComplicationData.Read(watchFace.Complications.GetValueOrDefault(TapsComplication.Id))?.Entries.Single();
        }
    }

    private static IReadOnlyList<ComplicationEntry> Ask(List<string> asked, string id)
    {
        lock (asked)
        {
            asked.Add(id);
        }

        return [new ComplicationEntry(id)];
    }

    internal static ServiceProvider CreateServices(params (string Id, Func<IReadOnlyList<ComplicationEntry>> GetEntries)[] complications)
    {
        return CreateServices(null, complications);
    }

    private static ServiceProvider CreateServices(List<string>? failures, params (string Id, Func<IReadOnlyList<ComplicationEntry>> GetEntries)[] complications)
    {
        return CreateServices(failures, [.. complications.Select(complication =>
            new ComplicationRegistration(complication.Id, _ => new Provider(() => Task.FromResult(complication.GetEntries()))))]);
    }

    private static ServiceProvider CreateServices(List<string>? failures, params ComplicationRegistration[] complications)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAppInfo>(new FakeGlanceAppInfo());
        services.AddSingleton(failures is null
            ? TestWatchEvents.Unguarded
            : new WatchEvents((name, exception) => failures.Add($"{name}: {exception.Message}")));
        foreach (var complication in complications)
        {
            services.AddSingleton(complication);
        }

        return services.BuildServiceProvider();
    }

    private sealed class Provider(Func<Task<IReadOnlyList<ComplicationEntry>>> getEntries) : IComplicationProvider
    {
        public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
        {
            return getEntries();
        }
    }

    private sealed class StepsProvider : IComplicationProvider
    {
        public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComplicationEntry>>([]);
        }
    }
}
