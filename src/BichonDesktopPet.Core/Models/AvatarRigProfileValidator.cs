using System;
using System.Linq;

namespace BichonDesktopPet.Core.Models;

public static class AvatarRigProfileValidator
{
    public const int MaximumAnimationGroupNameLength = 128;

    public static AvatarRigProfile NormalizeOrDefault(AvatarRigProfile? profile)
    {
        if (profile is null) return new AvatarRigProfile();

        return new AvatarRigProfile
        {
            IdleAnimationGroup = NormalizeName(profile.IdleAnimationGroup),
            GreetingAnimationGroup = NormalizeName(profile.GreetingAnimationGroup),
            HappyAnimationGroup = NormalizeName(profile.HappyAnimationGroup),
            ExcitedAnimationGroup = NormalizeName(profile.ExcitedAnimationGroup),
            SleepyAnimationGroup = NormalizeName(profile.SleepyAnimationGroup)
        };
    }

    public static bool TryNormalize(
        AvatarRigProfile? profile,
        out AvatarRigProfile normalized,
        out string error)
    {
        if (profile is null)
        {
            normalized = new AvatarRigProfile();
            error = "Rig Profile 不能为空。";
            return false;
        }

        var values = new[]
        {
            profile.IdleAnimationGroup,
            profile.GreetingAnimationGroup,
            profile.HappyAnimationGroup,
            profile.ExcitedAnimationGroup,
            profile.SleepyAnimationGroup
        };

        if (values.Any(value =>
            (value?.Trim().Length ?? 0) > MaximumAnimationGroupNameLength ||
            (value?.Any(char.IsControl) ?? false)))
        {
            normalized = new AvatarRigProfile();
            error = $"动画组名称不能超过 {MaximumAnimationGroupNameLength} 个字符，也不能包含控制字符。";
            return false;
        }

        normalized = NormalizeOrDefault(profile);
        error = string.Empty;
        return true;
    }

    private static string NormalizeName(string? value)
    {
        var normalized = value?.Trim() ?? string.Empty;
        return normalized.Length <= MaximumAnimationGroupNameLength && !normalized.Any(char.IsControl)
            ? normalized
            : string.Empty;
    }
}
