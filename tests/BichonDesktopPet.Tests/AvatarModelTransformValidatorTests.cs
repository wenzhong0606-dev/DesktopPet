using BichonDesktopPet.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class AvatarModelTransformValidatorTests
{
    [TestMethod]
    public void NormalizeOrDefault_ClampsOutOfRangeAndReplacesNonFiniteValues()
    {
        var normalized = AvatarModelTransformValidator.NormalizeOrDefault(new AvatarModelTransform
        {
            Scale = double.PositiveInfinity,
            OffsetX = -100,
            OffsetY = 100,
            OffsetZ = double.NaN,
            RotationYDegrees = 999
        });

        Assert.AreEqual(1.0, normalized.Scale);
        Assert.AreEqual(AvatarModelTransformValidator.MinimumOffset, normalized.OffsetX);
        Assert.AreEqual(AvatarModelTransformValidator.MaximumOffset, normalized.OffsetY);
        Assert.AreEqual(0.0, normalized.OffsetZ);
        Assert.AreEqual(AvatarModelTransformValidator.MaximumRotationYDegrees, normalized.RotationYDegrees);
    }

    [TestMethod]
    public void TryNormalize_RejectsNonFiniteAndOutOfRangeValues()
    {
        Assert.IsFalse(AvatarModelTransformValidator.TryNormalize(
            new AvatarModelTransform { Scale = double.NaN },
            out _,
            out var nonFiniteError));
        Assert.IsFalse(string.IsNullOrWhiteSpace(nonFiniteError));

        Assert.IsFalse(AvatarModelTransformValidator.TryNormalize(
            new AvatarModelTransform { OffsetY = AvatarModelTransformValidator.MaximumOffset + 0.01 },
            out _,
            out var rangeError));
        Assert.IsFalse(string.IsNullOrWhiteSpace(rangeError));
    }

    [TestMethod]
    public void TryNormalize_ReturnsAnIndependentNormalizedCopy()
    {
        var source = new AvatarModelTransform
        {
            Scale = 1.5,
            OffsetX = 0.25,
            OffsetY = -0.5,
            OffsetZ = 0.75,
            RotationYDegrees = 90
        };

        Assert.IsTrue(AvatarModelTransformValidator.TryNormalize(source, out var normalized, out var error), error);
        Assert.AreNotSame(source, normalized);
        Assert.AreEqual(source.Scale, normalized.Scale);
        Assert.AreEqual(source.OffsetX, normalized.OffsetX);
        Assert.AreEqual(source.OffsetY, normalized.OffsetY);
        Assert.AreEqual(source.OffsetZ, normalized.OffsetZ);
        Assert.AreEqual(source.RotationYDegrees, normalized.RotationYDegrees);
    }
}
