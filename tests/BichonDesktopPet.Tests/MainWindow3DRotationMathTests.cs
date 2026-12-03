using System;
using BichonDesktopPet.App.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class MainWindow3DRotationMathTests
{
    [TestMethod]
    public void DefaultCameraAzimuthLooksTowardTheFrontOfTheCharacter()
    {
        Assert.AreEqual(Math.PI / 2, MainWindow3DRotationMath.DefaultCameraAlpha, 1e-12);
    }

    [TestMethod]
    public void HorizontalDragMovesTheViewInThePointerDirectionAtTheConfiguredSensitivity()
    {
        var result = MainWindow3DRotationMath.ApplyHorizontalDrag(
            MainWindow3DRotationMath.DefaultCameraAlpha,
            100);

        Assert.AreEqual(
            MainWindow3DRotationMath.Normalize(Math.PI / 2 + 1.2),
            result,
            1e-12);
    }

    [TestMethod]
    public void HorizontalDragWrapsAnglesIntoTheSupportedRange()
    {
        var result = MainWindow3DRotationMath.ApplyHorizontalDrag(Math.PI, -100);

        Assert.IsTrue(result > -Math.PI);
        Assert.IsTrue(result <= Math.PI);
    }

    [TestMethod]
    public void ZeroMovementPreservesTheCurrentAzimuth()
    {
        const double alpha = -0.75;

        Assert.AreEqual(alpha, MainWindow3DRotationMath.ApplyHorizontalDrag(alpha, 0), 1e-12);
    }

    [TestMethod]
    public void NonFinitePointerMovementIsRejected()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => MainWindow3DRotationMath.ApplyHorizontalDrag(0, double.NaN));
    }
}
