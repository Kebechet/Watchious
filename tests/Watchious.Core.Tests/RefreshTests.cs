using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// A List that is pulled down to load its rows again (https://github.com/Kebechet/Watchious/issues/129).
public class RefreshTests
{
    [Fact]
    public async Task Pull_ShowsTheSpinnerUntilTheHandlerHasEnded()
    {
        // Arrange
        var loads = new Loads { Task = new TaskCompletionSource() };
        await using var watch = await StartAsync(loads);
        var list = watch.Find<List>();

        // Act
        var pull = watch.Find<Label>("Row 1").PullToRefreshAsync();
        await watch.WaitUntilAsync(() => list.GetAttribute("IsRefreshing") == "true", TestContext.Current.CancellationToken);
        var refreshesWhileLoading = list.GetAttribute("Refreshes");
        loads.Task.SetResult();
        await pull;
        // The pull itself has already ended when the handler took longer than a test's action waits.
        await watch.WaitUntilAsync(() => list.GetAttribute("IsRefreshing") is null, TestContext.Current.CancellationToken);

        // Assert
        refreshesWhileLoading.ShouldBeNull();
        list.GetAttribute("IsRefreshing").ShouldBeNull();
        list.GetAttribute("Refreshes").ShouldBe("1");
        watch.Find<Label>("Row 2").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task HandlerThatEndsAtOnce_TellsTheWatchThatItHasRun()
    {
        // Arrange
        await using var watch = await StartAsync(new Loads());

        // Act
        await watch.Find<List>().PullToRefreshAsync();
        await watch.Find<List>().PullToRefreshAsync();

        // Assert
        watch.Find<List>().GetAttribute("Refreshes").ShouldBe("2");
        watch.Find<Label>("Row 3").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task HandlerThatFails_EndsTheSpinner()
    {
        // Arrange
        var loads = new Loads { Task = new TaskCompletionSource() };
        await using var watch = await StartAsync(loads);
        var list = watch.Find<List>();

        // Act
        var pull = list.PullToRefreshAsync();
        await watch.WaitUntilAsync(() => list.GetAttribute("IsRefreshing") == "true", TestContext.Current.CancellationToken);
        loads.Task.SetException(new InvalidOperationException("No connection"));
        await Record.ExceptionAsync(() => pull);
        await watch.WaitUntilAsync(() => list.GetAttribute("IsRefreshing") is null, TestContext.Current.CancellationToken);

        // Assert
        watch.Errors.Single().Message.ShouldBe("No connection");
        list.GetAttribute("Refreshes").ShouldBe("1");
    }

    [Fact]
    public async Task IsRefreshing_ShowsTheSpinnerWithoutAPull()
    {
        // Act
        var loading = await SingleControl.RenderAsync(typeof(List), new() { ["IsRefreshing"] = true });
        var loaded = await SingleControl.RenderAsync(typeof(List), []);

        // Assert
        loading.Attribute("IsRefreshing").ShouldBe("true");
        loading.Events.ShouldNotContainKey("refreshing");
        loaded.Attributes.ShouldNotContainKey("IsRefreshing");
        loaded.Attributes.ShouldNotContainKey("Refreshes");
    }

    [Fact]
    public async Task PullToRefresh_FailsWhereNothingListens()
    {
        // Arrange
        await using var watch = await StartAsync(new Loads { IsRefreshable = false });

        // Act
        var pull = () => watch.Find<Label>("Row 1").PullToRefreshAsync();

        // Assert
        (await pull.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("a pull down");
    }

    private static Task<TestWatch> StartAsync(Loads loads) =>
        TestWatch.StartAsync(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<RefreshPage>().Build(),
            new TestWatchOptions { ConfigureServices = services => services.AddSingleton(loads) });

    private sealed class Loads
    {
        // Null when the rows are there at once.
        public TaskCompletionSource? Task { get; init; }

        public bool IsRefreshable { get; init; } = true;
    }

    private sealed class RefreshPage : ComponentBase
    {
        private int _rows = 1;

        [Inject]
        private Loads Loads { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<List>(0);
            if (Loads.IsRefreshable)
            {
                builder.AddComponentParameter(1, nameof(List.Refreshing), EventCallback.Factory.Create(this, LoadAsync));
            }

            builder.AddComponentParameter(2, nameof(List.ChildContent), (RenderFragment)(rows =>
            {
                for (var row = 1; row <= _rows; row++)
                {
                    var text = $"Row {row}";
                    rows.OpenComponent<Label>(0);
                    rows.AddComponentParameter(1, nameof(Label.ChildContent), (RenderFragment)(label => label.AddContent(0, text)));
                    rows.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }

        private async Task LoadAsync()
        {
            if (Loads.Task is not null)
            {
                await Loads.Task.Task;
            }

            _rows++;
        }
    }
}
