namespace BichonDesktopPet.Core.Models;

public static class AvatarModelTransformValidator
{
    public const double MinimumScale = 0.1;
    public const double MaximumScale = 10.0;
    public const double MinimumOffset = -2.0;
    public const double MaximumOffset = 2.0;
    public const double MinimumRotationYDegrees = -180.0;
    public const double MaximumRotationYDegrees = 180.0;

    public static AvatarModelTransform NormalizeOrDefault(AvatarModelTransform? transform)
    {
        if (transform is null) return new AvatarModelTransform();

        return new AvatarModelTransform
        {
            Scale = ClampFinite(transform.Scale, 1.0, MinimumScale, MaximumScale),
            OffsetX = ClampFinite(transform.OffsetX, 0.0, MinimumOffset, MaximumOffset),
            OffsetY = ClampFinite(transform.OffsetY, 0.0, MinimumOffset, MaximumOffset),
            OffsetZ = ClampFinite(transform.OffsetZ, 0.0, MinimumOffset, MaximumOffset),
            RotationYDegrees = ClampFinite(
                transform.RotationYDegrees, 0.0, MinimumRotationYDegrees, MaximumRotationYDegrees)
        };
    }

    public static bool TryNormalize(
        AvatarModelTransform? transform,
        out AvatarModelTransform normalized,
        out string error)
    {
        if (transform is null)
        {
            normalized = new AvatarModelTransform();
            error = "模型变换不能为空。";
            return false;
        }

        if (!double.IsFinite(transform.Scale) ||
            !double.IsFinite(transform.OffsetX) ||
            !double.IsFinite(transform.OffsetY) ||
            !double.IsFinite(transform.OffsetZ) ||
            !double.IsFinite(transform.RotationYDegrees))
        {
            normalized = new AvatarModelTransform();
            error = "模型变换必须使用有限数值。";
            return false;
        }

        if (transform.Scale is < MinimumScale or > MaximumScale)
        {
            normalized = new AvatarModelTransform();
            error = $"模型缩放必须在 {MinimumScale} 到 {MaximumScale} 之间。";
            return false;
        }

        if (transform.OffsetX is < MinimumOffset or > MaximumOffset ||
            transform.OffsetY is < MinimumOffset or > MaximumOffset ||
            transform.OffsetZ is < MinimumOffset or > MaximumOffset)
        {
            normalized = new AvatarModelTransform();
            error = $"模型位置偏移必须在 {MinimumOffset} 到 {MaximumOffset} 之间。";
            return false;
        }

        if (transform.RotationYDegrees is < MinimumRotationYDegrees or > MaximumRotationYDegrees)
        {
            normalized = new AvatarModelTransform();
            error = $"模型 Y 轴旋转必须在 {MinimumRotationYDegrees} 到 {MaximumRotationYDegrees} 度之间。";
            return false;
        }

        normalized = new AvatarModelTransform
        {
            Scale = transform.Scale,
            OffsetX = transform.OffsetX,
            OffsetY = transform.OffsetY,
            OffsetZ = transform.OffsetZ,
            RotationYDegrees = transform.RotationYDegrees
        };
        error = string.Empty;
        return true;
    }

    private static double ClampFinite(double value, double fallback, double minimum, double maximum) =>
        double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
