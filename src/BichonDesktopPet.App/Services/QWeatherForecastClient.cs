using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Models;

namespace BichonDesktopPet.App.Services;

public sealed class QWeatherForecastClient : IWeatherProvider
{
    private readonly HttpClient _client;
    private readonly Uri _baseUri;
    private readonly string _key;

    public QWeatherForecastClient(HttpClient client, string host, string apiKey)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        if (!Uri.TryCreate("https://" + host, UriKind.Absolute, out var uri) ||
            !uri.Host.EndsWith(".qweatherapi.com", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || !uri.IsDefaultPort)
            throw new ArgumentException("A dedicated QWeather API host is required.", nameof(host));
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("A weather credential is required.", nameof(apiKey));
        _baseUri = uri;
        _key = apiKey;
    }

    public static QWeatherForecastClient? FromEnvironment(HttpClient client)
    {
        var host = Environment.GetEnvironmentVariable("QWEATHER_API_HOST");
        var key = Environment.GetEnvironmentVariable("QWEATHER_API_KEY");
        return string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(key)
            ? null : new QWeatherForecastClient(client, host.Trim(), key.Trim());
    }

    public async Task<CareLocation?> ResolveCityAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        using var document = await ReadAsync("geo/v2/city/lookup?location=" +
            Uri.EscapeDataString(query.Trim()) + "&number=2&lang=zh", cancellationToken);
        var root = document.RootElement;
        if (Text(root, "code") == "404") return null;
        if (Text(root, "code") != "200") throw new JsonException("City lookup failed.");
        var locations = root.GetProperty("location");
        // Do not silently choose an ambiguous city.
        if (locations.GetArrayLength() != 1) return null;
        var city = locations[0];
        var name = Text(city, "name");
        var country = Text(city, "country");
        var zone = Text(city, "tz");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(country) ||
            string.IsNullOrWhiteSpace(zone) ||
            !double.TryParse(Text(city, "lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(Text(city, "lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ||
            !(lat is >= -90 and <= 90) || !(lon is >= -180 and <= 180))
            return null;
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(zone); }
        catch (TimeZoneNotFoundException) { return null; }
        catch (InvalidTimeZoneException) { return null; }
        var admin = Text(city, "adm1");
        return new CareLocation(string.IsNullOrWhiteSpace(admin) ? $"{name}, {country}" :
            $"{name}, {admin}, {country}", name, country, lat, lon, zone, "manual", DateTimeOffset.UtcNow);
    }

    public async Task<WeatherSnapshot> GetForecastAsync(CareLocation location, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(location);
        if (!(location.Latitude is >= -90 and <= 90) || !(location.Longitude is >= -180 and <= 180))
            throw new ArgumentException("Invalid city coordinates.", nameof(location));
        var coordinates = FormattableString.Invariant($"{location.Latitude:F2}/{location.Longitude:F2}");
        using var current = await ReadAsync("weather/v1/current/" + coordinates, cancellationToken);
        using var forecast = await ReadAsync("weather/v1/hourly/" + coordinates + "?hours=12&localTime=false", cancellationToken);
        var hours = new List<WeatherHour>();
        foreach (var hour in forecast.RootElement.GetProperty("hours").EnumerateArray())
        {
            var time = hour.GetProperty("forecastTime").GetString();
            if (time is null || !time.EndsWith("Z", StringComparison.OrdinalIgnoreCase) ||
                !DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
                throw new JsonException("Invalid UTC forecast timestamp.");
            var precipitation = Property(hour, "precipitation");
            var probability = Number(precipitation, "probability");
            // The provider reports all precipitation types, not just rain.
            var rain = Text(precipitation, "type") == "rain" && probability is >= 0 and <= 1
                ? probability * 100 : null;
            hours.Add(new WeatherHour(timestamp, Measure(hour, "temperature", "°C"),
                Measure(hour, "feelsLike", "°C"), rain, Measure(precipitation, "amount", "mm")));
        }

        var root = current.RootElement;
        var validTime = Text(root, "validTime");
        var now = DateTimeOffset.UtcNow;
        if (validTime is null || !validTime.EndsWith("Z", StringComparison.OrdinalIgnoreCase) ||
            !DateTimeOffset.TryParse(validTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out var observed) ||
            observed > now || now - observed > TimeSpan.FromHours(2))
            throw new JsonException("Current weather timestamp is missing or stale.");
        var attributions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var response in new[] { root, forecast.RootElement })
        {
            var values = Property(Property(response, "metadata"), "attributions");
            if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() == 0)
                throw new JsonException("Missing weather attribution.");
            foreach (var value in values.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
                    throw new JsonException("Invalid weather attribution.");
                attributions.Add(value.GetString()!);
            }
        }
        return new WeatherSnapshot(now, Measure(root, "temperature", "°C"),
            Measure(root, "feelsLike", "°C"), null, null, hours)
        {
            Attribution = "天气及城市数据：和风天气；" + string.Join("；", attributions)
        };
    }

    private async Task<JsonDocument> ReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_baseUri, path));
        request.Headers.Add("X-QW-Api-Key", _key);
        using var response = await _client.SendAsync(request, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement element, string name) =>
        Property(element, name) is var value && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? Number(JsonElement element, string name) =>
        Property(element, name) is var value && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;

    private static double? Measure(JsonElement element, string name, string unit)
    {
        var measure = Property(element, name);
        return Text(measure, "unit") == unit ? Number(measure, "value") : null;
    }
}
