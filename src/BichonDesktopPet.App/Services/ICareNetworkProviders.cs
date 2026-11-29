using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.Core.Models;

namespace BichonDesktopPet.App.Services;

public interface IIpLocationProvider
{
    Task<IpLocationResult> ResolveCurrentAsync(CancellationToken cancellationToken = default);
}

public interface IWeatherProvider
{
    Task<CareLocation?> ResolveCityAsync(string query, CancellationToken cancellationToken = default);
    Task<WeatherSnapshot> GetForecastAsync(CareLocation location, CancellationToken cancellationToken = default);
}
