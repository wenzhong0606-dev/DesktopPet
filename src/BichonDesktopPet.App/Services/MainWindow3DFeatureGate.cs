using System;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DFeatureGate
{
    public const string EnvironmentVariable = "BICHON_M6_3D_MAIN_WINDOW";

    public static bool IsEnabled(string? environmentValue) =>
        string.Equals(environmentValue, "1", StringComparison.Ordinal);
}
