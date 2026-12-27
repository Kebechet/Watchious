using System.Globalization;
using System.Net;

namespace Watchious.Core.Tests;

// Stands for Open-Meteo, with an answer of 27 December 2026.
internal sealed class WeatherNetwork : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];

    public string Answer { get; set; } = AnswerWith(temperature: -8.4, weatherCode: 73);

    public Exception? Failure { get; set; }

    public static string AnswerWith(double temperature, int weatherCode)
    {
        var value = temperature.ToString(CultureInfo.InvariantCulture);
        return $$"""
            {"latitude":49.1669,"longitude":20.143585,"generationtime_ms":0.079,"utc_offset_seconds":0,"timezone":"GMT","timezone_abbreviation":"GMT","elevation":2162.0,
            "current_units":{"time":"iso8601","interval":"seconds","temperature_2m":"°C","weather_code":"wmo code","is_day":""},
            "current":{"time":"2026-12-27T01:00","interval":900,"temperature_2m":{{value}},"weather_code":{{weatherCode}},"is_day":0} }
            """;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        return Failure is null
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Answer) })
            : Task.FromException<HttpResponseMessage>(Failure);
    }
}
