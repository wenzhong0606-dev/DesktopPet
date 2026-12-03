using System;

namespace BichonDesktopPet.App.Services;

public static class ThreeDPreviewFeatureGate
{
    public static bool IsEnabled(string? environmentValue) =>
        string.Equals(environmentValue, "1", StringComparison.Ordinal);
}
