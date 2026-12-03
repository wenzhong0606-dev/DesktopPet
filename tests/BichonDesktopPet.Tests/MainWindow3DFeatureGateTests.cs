using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class MainWindow3DFeatureGateTests
{
    [TestMethod]
    public void MainWindow3DIsDisabledWithoutExplicitOptIn()
    {
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled(null));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled(string.Empty));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled("true"));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled(" 1"));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled("1 "));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled("0"));
    }

    [TestMethod]
    public void MainWindow3DRequiresExactOptInValue()
    {
        Assert.IsTrue(MainWindow3DFeatureGate.IsEnabled("1"));
    }
}
