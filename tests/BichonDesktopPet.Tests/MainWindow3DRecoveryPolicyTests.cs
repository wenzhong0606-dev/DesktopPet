using System;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class MainWindow3DRecoveryPolicyTests
{
    [TestMethod]
    public void ContextLossDoesNotImmediatelyTriggerPngFallback()
    {
        Assert.IsFalse(MainWindow3DRecoveryPolicy.HasTimedOut(TimeSpan.Zero));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.HasTimedOut(TimeSpan.FromSeconds(3)));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.HasTimedOut(
            MainWindow3DRecoveryPolicy.ContextRestoreTimeout - TimeSpan.FromMilliseconds(1)));
    }

    [TestMethod]
    public void ContextLossTriggersFallbackAtTheConfiguredTimeout()
    {
        Assert.IsTrue(MainWindow3DRecoveryPolicy.HasTimedOut(
            MainWindow3DRecoveryPolicy.ContextRestoreTimeout));
        Assert.IsTrue(MainWindow3DRecoveryPolicy.HasTimedOut(
            MainWindow3DRecoveryPolicy.ContextRestoreTimeout + TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public void NegativeElapsedTimeDoesNotTriggerFallback()
    {
        Assert.IsFalse(MainWindow3DRecoveryPolicy.HasTimedOut(TimeSpan.FromSeconds(-1)));
    }
}
