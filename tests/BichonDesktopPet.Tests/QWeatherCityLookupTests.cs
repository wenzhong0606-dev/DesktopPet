using System;
using System.Net.Http;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class QWeatherCityLookupTests
{
    private const string City = """
        {"name":"北京","country":"中国","adm1":"北京市","lat":"39.90","lon":"116.40","tz":"Asia/Shanghai"}
        """;

    [TestMethod]
    public async Task Lookup_MapsCityAndSendsCredentialOnlyInHeader()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            Assert.IsTrue(request.Headers.Contains("X-QW-Api-Key"));
            Assert.IsFalse(request.RequestUri!.AbsoluteUri.Contains("test-secret"));
            return StubHttpMessageHandler.Json("{\"code\":\"200\",\"location\":[" + City + "]}");
        });
        using var client = new HttpClient(handler);
        var result = await new QWeatherForecastClient(client, "demo.qweatherapi.com", "test-secret").ResolveCityAsync("北京");
        Assert.IsNotNull(result);
        Assert.AreEqual("北京", result!.City);
        Assert.AreEqual(39.90, result.Latitude);
        Assert.AreEqual("/geo/v2/city/lookup", handler.LastUri!.AbsolutePath);
    }

    [TestMethod]
    public async Task Lookup_RejectsAmbiguousOrInvalidCoordinates()
    {
        foreach (var entries in new[] { City + "," + City, City.Replace("39.90", "999"), City.Replace("Asia/Shanghai", "Invalid/Zone") })
        {
            using var client = new HttpClient(new StubHttpMessageHandler(_ =>
                StubHttpMessageHandler.Json("{\"code\":\"200\",\"location\":[" + entries + "]}")));
            Assert.IsNull(await new QWeatherForecastClient(client, "demo.qweatherapi.com", "key").ResolveCityAsync("北京"));
        }
    }

    [TestMethod]
    [DataRow("example.com")]
    [DataRow("demo.qweatherapi.com.evil.example")]
    [DataRow("demo.qweatherapi.com/path")]
    public void RejectsUnapprovedHost(string host)
    {
        using var client = new HttpClient();
        Assert.ThrowsException<ArgumentException>(() => new QWeatherForecastClient(client, host, "key"));
    }
}
