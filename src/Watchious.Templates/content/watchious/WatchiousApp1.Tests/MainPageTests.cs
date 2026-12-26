using Watchious.Controls;
using Watchious.Testing;

namespace WatchiousApp1.Tests;

public class MainPageTests
{
    [Fact]
    public async Task PlusOne_Counts()
    {
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);

        await watch.Find<Button>("+1").TapAsync();

        Assert.True(watch.Find<Label>("Count: 1").IsShown);
    }

    [Fact]
    public async Task Texts_AreInTheUsersLanguage()
    {
        var options = new TestWatchOptions { Language = "de" };

        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, options);

        Assert.True(watch.Find<Label>("Hallo, Uhr!").IsShown);
    }
}
