using System.Threading;
using System.Threading.Tasks;

namespace BichonDesktopPet.App.Services;

public sealed class UnavailableIpLocationProvider : IIpLocationProvider
{
    public Task<IpLocationResult> ResolveCurrentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new IpLocationResult(null, null,
            "暂未配置可信的国内网络出口风险检测服务"));
    }
}
