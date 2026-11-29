using System.Threading;
using System.Threading.Tasks;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class UnavailableIpLocationProviderTests
{
    [TestMethod]
    public async Task ResolveNeverReturnsTrustedCity()
    {
        IIpLocationProvider provider = new UnavailableIpLocationProvider();
        var result = await provider.ResolveCurrentAsync();
        Assert.IsFalse(result.IsTrusted);
        Assert.IsNull(result.City);
        Assert.IsNull(result.Country);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.RejectionReason));
    }

    [TestMethod]
    public async Task ResolveHonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsExceptionAsync<System.OperationCanceledException>(
            async () => { await new UnavailableIpLocationProvider().ResolveCurrentAsync(cancellation.Token); });
    }
}
