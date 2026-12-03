using System;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DRotationMath
{
    public const double DefaultCameraAlpha = Math.PI / 2;
    public const double RadiansPerDip = 0.012;

    public static double ApplyHorizontalDrag(double currentAlpha, double deltaDip)
    {
        if (!double.IsFinite(currentAlpha))
        {
            throw new ArgumentOutOfRangeException(nameof(currentAlpha), "Camera angle must be finite.");
        }
        if (!double.IsFinite(deltaDip))
        {
            throw new ArgumentOutOfRangeException(nameof(deltaDip), "Pointer movement must be finite.");
        }

        return Normalize(currentAlpha + (deltaDip * RadiansPerDip));
    }

    public static double Normalize(double angle)
    {
        if (!double.IsFinite(angle))
        {
            throw new ArgumentOutOfRangeException(nameof(angle), "Camera angle must be finite.");
        }

        var normalized = Math.IEEERemainder(angle, Math.Tau);
        return normalized <= -Math.PI ? normalized + Math.Tau : normalized;
    }
}
