using System;
using System.IO;

namespace BichonDesktopPet.App.Services;

public static class MainWindow3DFeatureGate
{
    public const string EnvironmentVariable = "BICHON_M6_3D_MAIN_WINDOW";
    public const string InitialLodEnvironmentVariable = "BICHON_M6_3D_MAIN_WINDOW_LOD";

    // 3D is enabled by default when the bundled runtime and model are present.
    // Set the variable to 0/false only for emergency diagnostics or compatibility fallback.
    public static bool IsEnabled(string? environmentValue) =>
        !string.Equals(environmentValue, "0", StringComparison.Ordinal) &&
        !string.Equals(environmentValue, "false", StringComparison.OrdinalIgnoreCase);

    public static bool HasRuntimeAssets(string assetDirectory)
    {
        if (string.IsNullOrWhiteSpace(assetDirectory)) return false;

        try
        {
            var root = Path.GetFullPath(assetDirectory);
            return File.Exists(Path.Combine(root, "desktop-pet-runtime.html")) &&
                File.Exists(Path.Combine(root, "desktop-pet-runtime.bundle.js")) &&
                File.Exists(Path.Combine(root, "runtime", "desktop_pet_runtime_lod0.glb")) &&
                File.Exists(Path.Combine(root, "runtime", "desktop_pet_runtime_lod1.glb"));
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool ShouldUse3DModel(bool hasModel, bool? userPreference) =>
        hasModel && userPreference != false;

    public static bool ShouldShowLoadingIndicator(
        bool shouldShow3D,
        bool isReady,
        bool hasFailed) =>
        shouldShow3D && !isReady && !hasFailed;

    public static string ResolveInitialLod(string? environmentValue) =>
        string.Equals(environmentValue, "lod1", StringComparison.OrdinalIgnoreCase) ? "lod1" : "lod0";
}
