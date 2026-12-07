using System;
using System.IO;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class MainWindow3DFeatureGateTests
{
    [TestMethod]
    public void MainWindow3DIsEnabledByDefaultUnlessExplicitlyDisabled()
    {
        Assert.IsTrue(MainWindow3DFeatureGate.IsEnabled(null));
        Assert.IsTrue(MainWindow3DFeatureGate.IsEnabled(string.Empty));
        Assert.IsTrue(MainWindow3DFeatureGate.IsEnabled("1"));
        Assert.IsTrue(MainWindow3DFeatureGate.IsEnabled("true"));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled("0"));
        Assert.IsFalse(MainWindow3DFeatureGate.IsEnabled("false"));
    }

    [TestMethod]
    public void RuntimeAssetsMustIncludePageBundleAndBothLods()
    {
        var directory = Path.Combine(Path.GetTempPath(), "BichonDesktopPet.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            Assert.IsFalse(MainWindow3DFeatureGate.HasRuntimeAssets(directory));
            Directory.CreateDirectory(Path.Combine(directory, "runtime"));
            File.WriteAllText(Path.Combine(directory, "desktop-pet-runtime.html"), string.Empty);
            File.WriteAllText(Path.Combine(directory, "desktop-pet-runtime.bundle.js"), string.Empty);
            File.WriteAllText(Path.Combine(directory, "runtime", "desktop_pet_runtime_lod0.glb"), string.Empty);
            Assert.IsFalse(MainWindow3DFeatureGate.HasRuntimeAssets(directory));
            File.WriteAllText(Path.Combine(directory, "runtime", "desktop_pet_runtime_lod1.glb"), string.Empty);
            Assert.IsTrue(MainWindow3DFeatureGate.HasRuntimeAssets(directory));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void AvailableModelIsPreferredUnlessUserExplicitlyChoosesPng()
    {
        Assert.IsTrue(MainWindow3DFeatureGate.ShouldUse3DModel(hasModel: true, userPreference: null));
        Assert.IsTrue(MainWindow3DFeatureGate.ShouldUse3DModel(hasModel: true, userPreference: true));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldUse3DModel(hasModel: true, userPreference: false));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldUse3DModel(hasModel: false, userPreference: null));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldUse3DModel(hasModel: false, userPreference: true));
    }

    [TestMethod]
    public void LoadingIndicatorIsShownOnlyWhileRequestedThreeDModelIsNotReadyOrFailed()
    {
        Assert.IsTrue(MainWindow3DFeatureGate.ShouldShowLoadingIndicator(
            shouldShow3D: true, isReady: false, hasFailed: false));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldShowLoadingIndicator(
            shouldShow3D: false, isReady: false, hasFailed: false));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldShowLoadingIndicator(
            shouldShow3D: true, isReady: true, hasFailed: false));
        Assert.IsFalse(MainWindow3DFeatureGate.ShouldShowLoadingIndicator(
            shouldShow3D: true, isReady: false, hasFailed: true));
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
