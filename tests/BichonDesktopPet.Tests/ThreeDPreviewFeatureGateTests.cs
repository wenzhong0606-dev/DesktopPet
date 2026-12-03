using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class ThreeDPreviewFeatureGateTests
{
    [TestMethod]
    public void TechnicalPreviewIsHiddenByDefaultForEveryBuildConfiguration()
    {
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled(null));
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled(string.Empty));
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled("true"));
        Assert.IsFalse(ThreeDPreviewFeatureGate.IsEnabled("0"));
        Assert.IsTrue(ThreeDPreviewFeatureGate.IsEnabled("1"));
    }
}
