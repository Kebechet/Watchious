using Xunit;

namespace Watchious.DeviceTests;

// The simulator's sockets work, so a request wouldn't show the handler that fails on a real watch
// (https://github.com/Kebechet/Watchious/issues/336).
public sealed class HttpClientFactoryTests(IHttpMessageHandlerFactory handlers, IHttpClientFactory clients)
{
    public void AClientGoesThroughURLSession()
    {
        // Act
        var handler = handlers.CreateHandler("any");

        // Assert
        while (handler is DelegatingHandler)
        {
            handler = ((DelegatingHandler)handler).InnerHandler!;
        }

        Assert.IsType<HttpClientHandler>(handler);
    }

    public async Task AnAppsOwnHandlerWins()
    {
        // Arrange
        using var client = clients.CreateClient(DeviceTestsApp.ClientWithItsOwnHandler);

        // Act
        var answer = await client.GetStringAsync("https://example.com");

        // Assert
        Assert.Equal("own", answer);
    }
}
