using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class ThreeDPreviewFeatureGateTests
{
    [TestMethod]
    public void DebugBuildShowsPreviewWithoutEnvironmentVariable()
    {
        Assert.IsTrue(ThreeDPreviewFeatureGate.IsEnabled(null, isDebugBuild: true));
    }

    [TestMethod]
    public void ReleaseBuildRequiresExactOptInValue()
    {
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled(null, isDebugBuild: false));
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled("true", isDebugBuild: false));
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled(" 1", isDebugBuild: false));
        Assert.IsTrue(ThreeDPreviewFeatureGate.IsEnabled("1", isDebugBuild: false));
    }
}
