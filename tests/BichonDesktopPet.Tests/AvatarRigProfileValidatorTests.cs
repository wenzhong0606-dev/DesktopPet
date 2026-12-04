using System;
using BichonDesktopPet.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class AvatarRigProfileValidatorTests
{
    [TestMethod]
    public void NormalizeOrDefaultTrimsGroupNamesAndKeepsExactClipIdentity()
    {
        var normalized = AvatarRigProfileValidator.NormalizeOrDefault(new AvatarRigProfile
        {
            IdleAnimationGroup = "  Idle ",
            GreetingAnimationGroup = "Greeting_A",
            HappyAnimationGroup = "Happy",
            ExcitedAnimationGroup = "Excited",
            SleepyAnimationGroup = "Sleep"
        });

        Assert.AreEqual("Idle", normalized.IdleAnimationGroup);
        Assert.AreEqual("Greeting_A", normalized.GreetingAnimationGroup);
        Assert.AreEqual("Happy", normalized.HappyAnimationGroup);
        Assert.AreEqual("Excited", normalized.ExcitedAnimationGroup);
        Assert.AreEqual("Sleep", normalized.SleepyAnimationGroup);
    }

    [TestMethod]
    public void NormalizeOrDefaultUsesEmptyMappingsForMissingOrUnsafePersistedValues()
    {
        Assert.AreEqual(string.Empty,
            AvatarRigProfileValidator.NormalizeOrDefault(null).IdleAnimationGroup);

        var normalized = AvatarRigProfileValidator.NormalizeOrDefault(new AvatarRigProfile
        {
            IdleAnimationGroup = new string('x', AvatarRigProfileValidator.MaximumAnimationGroupNameLength + 1),
            GreetingAnimationGroup = "Bad\u0001Name",
            HappyAnimationGroup = "  Happy  "
        });

        Assert.AreEqual(string.Empty, normalized.IdleAnimationGroup);
        Assert.AreEqual(string.Empty, normalized.GreetingAnimationGroup);
        Assert.AreEqual("Happy", normalized.HappyAnimationGroup);
    }

    [TestMethod]
    public void TryNormalizeRejectsNullOversizedAndControlCharacterNames()
    {
        Assert.IsFalse(AvatarRigProfileValidator.TryNormalize(null, out _, out var nullError));
        StringAssert.Contains(nullError, "不能为空");

        Assert.IsFalse(AvatarRigProfileValidator.TryNormalize(
            new AvatarRigProfile
            {
                IdleAnimationGroup = new string('x', AvatarRigProfileValidator.MaximumAnimationGroupNameLength + 1)
            },
            out _,
            out var lengthError));
        StringAssert.Contains(lengthError, "不能超过");

        Assert.IsFalse(AvatarRigProfileValidator.TryNormalize(
            new AvatarRigProfile { HappyAnimationGroup = "Bad\u0001Name" },
            out _,
            out var controlError));
        StringAssert.Contains(controlError, "控制字符");
    }

    [TestMethod]
    public void TryNormalizeAllowsOneClipToServeMultipleBehaviorStates()
    {
        var success = AvatarRigProfileValidator.TryNormalize(
            new AvatarRigProfile
            {
                IdleAnimationGroup = "Idle",
                GreetingAnimationGroup = "Idle",
                HappyAnimationGroup = "Idle"
            },
            out var normalized,
            out var error);

        Assert.IsTrue(success, error);
        Assert.AreEqual("Idle", normalized.IdleAnimationGroup);
        Assert.AreEqual("Idle", normalized.GreetingAnimationGroup);
        Assert.AreEqual("Idle", normalized.HappyAnimationGroup);
        Assert.AreEqual(string.Empty, normalized.ExcitedAnimationGroup);
    }
}
