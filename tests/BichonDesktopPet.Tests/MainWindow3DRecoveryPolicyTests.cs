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

    [TestMethod]
    public void DisposedOrRecoveredRendererNeverFallsBackFromAStaleContextLossTimer()
    {
        var timeout = MainWindow3DRecoveryPolicy.ContextRestoreTimeout;

        Assert.IsFalse(MainWindow3DRecoveryPolicy.ShouldFallbackToPng(
            rendererDisposed: true, recoveryPending: true, elapsed: timeout));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.ShouldFallbackToPng(
            rendererDisposed: false, recoveryPending: false, elapsed: timeout));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.ShouldFallbackToPng(
            rendererDisposed: false, recoveryPending: true, elapsed: timeout - TimeSpan.FromMilliseconds(1)));
        Assert.IsTrue(MainWindow3DRecoveryPolicy.ShouldFallbackToPng(
            rendererDisposed: false, recoveryPending: true, elapsed: timeout));
    }

    [TestMethod]
    public void RendererFailureIsRaisedOnceAndIgnoredAfterDisposal()
    {
        Assert.IsTrue(MainWindow3DRecoveryPolicy.ShouldSignalFailure(
            rendererDisposed: false, failureAlreadyRaised: false));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.ShouldSignalFailure(
            rendererDisposed: false, failureAlreadyRaised: true));
        Assert.IsFalse(MainWindow3DRecoveryPolicy.ShouldSignalFailure(
            rendererDisposed: true, failureAlreadyRaised: false));
    }
}
