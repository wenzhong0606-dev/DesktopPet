using System;

namespace BichonDesktopPet.App.Services;

public static class ThreeDPreviewFeatureGate
{
    public static bool IsEnabled(string? environmentValue, bool isDebugBuild) =>
        isDebugBuild || string.Equals(environmentValue, "1", StringComparison.Ordinal);
}
