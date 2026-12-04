namespace BichonDesktopPet.Core.Models;

/// <summary>
/// Per-avatar mapping from semantic pet behavior states to existing GLB animation group names.
/// This is clip selection only; it does not retarget or modify skeletons.
/// </summary>
public sealed class AvatarRigProfile
{
    public string IdleAnimationGroup { get; set; } = string.Empty;
    public string GreetingAnimationGroup { get; set; } = string.Empty;
    public string HappyAnimationGroup { get; set; } = string.Empty;
    public string ExcitedAnimationGroup { get; set; } = string.Empty;
    public string SleepyAnimationGroup { get; set; } = string.Empty;
}
