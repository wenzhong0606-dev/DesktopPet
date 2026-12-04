namespace BichonDesktopPet.Core.Models;

/// <summary>
/// Per-avatar display transform for an imported GLB model.
/// Offsets are normalized by the model's largest bounding-box dimension.
/// </summary>
public sealed class AvatarModelTransform
{
    public double Scale { get; set; } = 1.0;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public double OffsetZ { get; set; }
    public double RotationYDegrees { get; set; }
}
