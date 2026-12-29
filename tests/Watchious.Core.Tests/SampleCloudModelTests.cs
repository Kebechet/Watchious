using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.FoundationModels;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The Counter sample's page of Apple's model.
public sealed class SampleCloudModelTests
{
    private static readonly string Images = Path.Combine(
        HostCoverageTests.FindRepositoryRoot(), "samples", "Watchious.Samples.Counter.App", "Resources", "Images");

    private readonly FakeModelBackend _model = new();

    [Fact]
    public async Task Conversation_GoesOnWithTheNextQuestion()
    {
        // Arrange
        _model.Answers = [new("About"), new("About 384,400 km.")];
        await using var watch = await StartAsync();

        // Act
        await watch.Find<TextField>().EnterTextAsync("How far is the moon?");
        await WaitForTheEndAsync(watch);
        var answer = watch.Find<Label>(automationId: "answer").Text;
        await watch.Find<TextField>().EnterTextAsync("And the sun?");
        await WaitForTheEndAsync(watch);

        // Assert
        answer.ShouldBe("About 384,400 km.");
        var request = _model.Request.ShouldNotBeNull();
        request.History.ShouldBe([new ModelTurn(ModelTurnKind.User, "How far is the moon?"), new ModelTurn(ModelTurnKind.Answer, "About 384,400 km.")]);
        request.Prompt.ShouldNotBeNull().Text.ShouldBe("And the sun?");
    }

    [Fact]
    public async Task Model_ReadsTheBatteryOfTheWatch()
    {
        // Arrange
        _model.Answers = [new("Let me see."), new("Let me see.") { Calls = [new ModelCall("a1", "get_battery", "{}")] }];
        _model.AnswersAfterCalls = [new("It is at 42 %.")];
        await using var watch = await StartAsync(new TestDevice { BatteryPercent = 42 });

        // Act
        await watch.Find<TextField>().EnterTextAsync("How full is my battery?");
        await WaitForTheEndAsync(watch);

        // Assert
        watch.Find<Label>(automationId: "answer").Text.ShouldBe("It is at 42 %.");
        var result = _model.Request.ShouldNotBeNull().History[^1];
        result.Kind.ShouldBe(ModelTurnKind.Result);
        result.Text.ShouldContain("42");
    }

    [Fact]
    public async Task Model_SuggestsAWorkoutAsAnObject()
    {
        // Arrange
        _model.Answers = [new("""{"exercises":["10 squats","5 push-ups"],"minutes":12,"name":"Quick strength"}""") { Usage = new ModelUsage(1, 0, 1, 0) }];
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Button>("Suggest a workout").TapAsync();
        await watch.WaitForAsync("5 push-ups", cancellationToken: TestContext.Current.CancellationToken);
        var workout = watch.Find<Label>(automationId: "workout").Text;
        var status = watch.Find<Label>(automationId: "status").Text;
        var suggestion = _model.Request;
        await watch.Find<TextField>().EnterTextAsync("Why?");
        await WaitForTheEndAsync(watch);

        // Assert
        workout.ShouldBe("Quick strength, 12 min");
        status.ShouldBeEmpty();
        watch.FindAll<Label>(automationId: "workout").ShouldBeEmpty();
        var properties = suggestion.ShouldNotBeNull().Answer.ShouldNotBeNull().Root.Properties.ShouldNotBeNull();
        properties.Select(property => $"{property.Name}: {property.Part.Type}, {property.Description}").ShouldBe(
        [
            "name: string, At most three words.",
            "minutes: integer, How long it takes, all in all.",
            "exercises: array, Two to four exercises, each in a few words.",
        ]);
    }

    [Fact]
    public async Task Model_DescribesAPhoto()
    {
        // Arrange
        _model.Answers = [new("A lake at sunset.")];
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Button>("Describe a photo").TapAsync();
        await WaitForTheEndAsync(watch);
        var photos = watch.FindAll<Image>().Count;
        var contents = _model.Request.ShouldNotBeNull().Prompt.ShouldNotBeNull().Contents.ShouldNotBeNull();
        await watch.Find<TextField>().EnterTextAsync("And where?");
        await WaitForTheEndAsync(watch);

        // Assert
        photos.ShouldBe(1);
        watch.FindAll<Image>().ShouldBeEmpty();
        contents[0].Text.ShouldBe("What is in this photo?");
        contents[1].Picture.ShouldNotBeNull().Length.ShouldBe((int)new FileInfo(Path.Combine(Images, "lake.jpg")).Length);
        _model.Request.History.Count.ShouldBe(2);
    }

    [Fact]
    public async Task LastQuestionOfTheDay_OffersMore()
    {
        // Arrange
        await using var watch = await StartAsync();
        _model.Quota = new PrivateCloudComputeQuota { IsLimitReached = true, CanBeRaised = true };
        _model.Failure = new PrivateCloudComputeException(PrivateCloudComputeError.LimitReached, "No more.");

        // Act
        await watch.Find<TextField>().EnterTextAsync("How far is the moon?");
        await watch.WaitForAsync("You have asked all of today's questions.", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("More questions").TapAsync();

        // Assert
        _model.QuotaOptionsShown.ShouldBe(1);
    }

    [Fact]
    public async Task WatchWithoutTheModel_SaysSo()
    {
        // Arrange
        _model.Status = PrivateCloudComputeStatus.DeviceNotEligible;

        // Act
        await using var watch = await StartAsync();

        // Assert
        watch.Find<Label>(automationId: "status").Text.ShouldBe("This watch has no Apple Intelligence.");
        watch.FindAll<TextField>().ShouldBeEmpty();
    }

    private static async Task WaitForTheEndAsync(TestWatch watch)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (watch.Find<Label>(automationId: "status").Text.Length > 0)
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private Task<TestWatch> StartAsync(TestDevice? device = null)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = "/cloud-model",
            Device = device ?? new TestDevice(),
            ConfigureServices = services => services
                .AddSingleton<IPrivateCloudCompute>(new PrivateCloudCompute(_model))
                .AddSingleton<IFileSystem>(new FolderFileSystem(Images, Images)),
        });
    }
}
