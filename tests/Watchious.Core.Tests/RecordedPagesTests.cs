using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Hosting;
using Watchious.Navigation;
using WatchiousApp1;
using Xunit;

namespace Watchious.Core.Tests;

// Writes what the renderer sends for each page of the Counter sample and of the template's app to artifacts/sample-pages. The Compose host's
// PagesTest reads it from there: it draws every page on small and large watches with the largest text, and checks Google's rules for sizes.
public class RecordedPagesTests
{
    private static readonly string[] RoutesWithParameters = ["/alarm/1", "/goal/Steps", "/setting/Units", "/setup/1", "/summary/3", "/trip/Riverside", "/welcome/1"];

    // Their views are written in Kotlin and Swift, which the hosts' tests don't have, or are the watch's own.
    private static readonly string[] RoutesWithNativeViews = ["/chart", "/map", "/now-playing"];

    private static readonly string Folder = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "artifacts", "sample-pages");

    public static TheoryData<string> Routes =>
    [
        .. SamplePagesTests.PagesWithoutParameters.Select(row => row.Data).Concat(RoutesWithParameters).Except(RoutesWithNativeViews),
    ];

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task SamplePage_IsRecorded(string route)
    {
        await using var app = SampleApp.Create();
        await RecordAsync(app, route == "/" ? "first" : route.Trim('/').Replace('/', '-'), route);
    }

    [Fact]
    public async Task TemplatesPage_IsRecorded()
    {
        await using var app = WatchiousProgram.CreateWatchiousApp();
        await RecordAsync(app, "template", route: null);
    }

    private static async Task RecordAsync(WatchiousApp app, string name, string? route)
    {
        // Arrange
        var host = new GoldenHost(name);
        await app.StartAsync(host);

        // Act
        if (route is not null)
        {
            await app.Services.GetRequiredService<INavigation>().GoToAsync(route);
        }

        await app.SettleAsync(Task.CompletedTask);

        // Assert
        host.Errors.ShouldBeEmpty();
        host.Text.ShouldContain("Page");
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(Path.Combine(Folder, $"{name}.golden"), host.Text, TestContext.Current.CancellationToken);
    }
}
