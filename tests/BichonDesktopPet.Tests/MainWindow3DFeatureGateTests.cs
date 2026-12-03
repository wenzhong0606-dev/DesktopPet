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

    [TestMethod]
    public void InitialLodDefaultsToLod0UnlessLod1IsExplicitlySelected()
    {
        Assert.AreEqual("lod0", MainWindow3DFeatureGate.ResolveInitialLod(null));
        Assert.AreEqual("lod0", MainWindow3DFeatureGate.ResolveInitialLod(string.Empty));
        Assert.AreEqual("lod0", MainWindow3DFeatureGate.ResolveInitialLod("lod2"));
        Assert.AreEqual("lod0", MainWindow3DFeatureGate.ResolveInitialLod("1"));
        Assert.AreEqual("lod1", MainWindow3DFeatureGate.ResolveInitialLod("lod1"));
        Assert.AreEqual("lod1", MainWindow3DFeatureGate.ResolveInitialLod("LOD1"));
    }
}
