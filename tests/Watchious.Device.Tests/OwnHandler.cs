namespace Watchious.DeviceTests;

internal sealed class OwnHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent("own") });
    }
}
