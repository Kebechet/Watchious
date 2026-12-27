using Xunit;

namespace Watchious.DeviceTests;

public sealed class AppConfigurationTests
{
    // In the app's runtimeconfig.json, which Mono doesn't find by itself on every watch:
    // https://github.com/Kebechet/Watchious/issues/377
    public void OptionOfTheProjectIsKnown()
    {
        // Act
        var value = AppContext.GetData("Watchious.DeviceTests.Option");

        // Assert
        Assert.Equal("from the project", value);
    }
}
