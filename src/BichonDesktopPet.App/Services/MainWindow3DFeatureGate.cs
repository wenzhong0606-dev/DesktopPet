using System;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DFeatureGate
{
    public const string EnvironmentVariable = "BICHON_M6_3D_MAIN_WINDOW";
    public const string InitialLodEnvironmentVariable = "BICHON_M6_3D_MAIN_WINDOW_LOD";

    public static bool IsEnabled(string? environmentValue) =>
        string.Equals(environmentValue, "1", StringComparison.Ordinal);

    public static string ResolveInitialLod(string? environmentValue) =>
        string.Equals(environmentValue, "lod1", StringComparison.OrdinalIgnoreCase) ? "lod1" : "lod0";
}
