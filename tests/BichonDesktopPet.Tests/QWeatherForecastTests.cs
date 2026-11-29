using System;
using System.Net.Http;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class QWeatherForecastTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Forecast_MapsRainAndAttributionOrRejectsStaleObservation(bool stale)
    {
        var now = DateTimeOffset.UtcNow;
        var observed = now.AddMinutes(stale ? -121 : -5).ToString("yyyy-MM-ddTHH:mm'Z'");
        var hour = now.AddHours(1).ToString("yyyy-MM-ddTHH:mm'Z'");
        var handler = new StubHttpMessageHandler(request =>
            StubHttpMessageHandler.Json(request.RequestUri!.AbsolutePath.Contains("/current/")
                ? "{\"validTime\":\"" + observed + "\",\"metadata\":{\"attributions\":[\"current-source\"]},\"temperature\":{\"value\":5,\"unit\":\"°C\"}}"
                : "{\"metadata\":{\"attributions\":[\"hourly-source\"]},\"hours\":[{\"forecastTime\":\"" + hour + "\",\"precipitation\":{\"type\":\"rain\",\"probability\":0.8}}]}"));
        using var client = new HttpClient(handler);
        var provider = new QWeatherForecastClient(client, "demo.qweatherapi.com", "key");
        var location = new CareLocation("北京", "北京", "中国", 39.9, 116.4, "Asia/Shanghai", "manual", now);
        if (stale)
        {
            await Assert.ThrowsExceptionAsync<System.Text.Json.JsonException>(() => provider.GetForecastAsync(location));
            return;
        }
        var snapshot = await provider.GetForecastAsync(location);
        Assert.AreEqual(5d, snapshot.CurrentTemperatureC!.Value);
        Assert.AreEqual(80d, snapshot.UpcomingHours[0].PrecipitationProbability!.Value);
        StringAssert.Contains(snapshot.Attribution!, "current-source");
        StringAssert.Contains(snapshot.Attribution!, "hourly-source");
    }

    [TestMethod]
    [DataRow(302)]
    [DataRow(401)]
    [DataRow(429)]
    [DataRow(503)]
    public async Task Forecast_RejectsHttpFailure(int status)
    {
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.Json("{}", (System.Net.HttpStatusCode)status)));
        var provider = new QWeatherForecastClient(client, "demo.qweatherapi.com", "key");
        var location = new CareLocation("北京", "北京", "中国", 39.9, 116.4, "Asia/Shanghai", "manual", DateTimeOffset.UtcNow);
        await Assert.ThrowsExceptionAsync<HttpRequestException>(() => provider.GetForecastAsync(location));
    }

    [TestMethod]
    public async Task Forecast_RejectsMissingAttribution()
    {
        var observed = DateTimeOffset.UtcNow.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm'Z'");
        using var client = new HttpClient(new StubHttpMessageHandler(request =>
            StubHttpMessageHandler.Json(request.RequestUri!.AbsolutePath.Contains("/current/")
                ? "{\"validTime\":\"" + observed + "\"}"
                : "{\"hours\":[]}")));
        var provider = new QWeatherForecastClient(client, "demo.qweatherapi.com", "key");
        var location = new CareLocation("北京", "北京", "中国", 39.9, 116.4, "Asia/Shanghai", "manual", DateTimeOffset.UtcNow);
        await Assert.ThrowsExceptionAsync<System.Text.Json.JsonException>(() => provider.GetForecastAsync(location));
    }

    [TestMethod]
    public async Task CancelledCityLookupNeverInvokesTransport()
    {
        using var cancellation = new System.Threading.CancellationTokenSource();
        cancellation.Cancel();
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            throw new InvalidOperationException("Transport must not be invoked")));
        var provider = new QWeatherForecastClient(client, "demo.qweatherapi.com", "key");
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            async () => { await provider.ResolveCityAsync("北京", cancellation.Token); });
    }
}
