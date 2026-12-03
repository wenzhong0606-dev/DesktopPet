using System;
using System.IO;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;

namespace BichonDesktopPet.App.Services;

public sealed class GlbResourceWarningException : Exception
{
    public GlbResourceWarningException(GlbInspectionResult inspection)
        : base(inspection.WarningMessage)
    {
        Inspection = inspection;
    }

    public GlbInspectionResult Inspection { get; }
}

/// <summary>Copies a source GLB into a private staging file before inspecting and importing it.</summary>
public sealed class GlbAvatarImportService
{
    private readonly AvatarCatalogService _catalog;
    private readonly Action<string, Exception?>? _log;

    public GlbAvatarImportService(AvatarCatalogService catalog, Action<string, Exception?>? log = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _log = log;
    }

    public AvatarProfile Import(
        string sourcePath,
        string displayName,
        string species,
        string modelLicense,
        bool allowResourceWarnings = false)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            throw new ArgumentException("请选择一个 GLB 文件。", nameof(sourcePath));
        if (sourcePath.StartsWith(@"\\", StringComparison.Ordinal) || sourcePath.StartsWith("//", StringComparison.Ordinal))
            throw new InvalidDataException("不允许从网络共享路径导入模型。");
        if (!string.Equals(Path.GetExtension(sourcePath), ".glb", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("仅支持 .glb 文件。");
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("找不到所选 GLB 文件。", sourcePath);

        var sourceInfo = new FileInfo(sourcePath);
        if (sourceInfo.Length < 28 || sourceInfo.Length > AvatarCatalogService.MaximumModelBytes)
            throw new InvalidDataException("GLB 文件必须在 28 字节到 100 MiB 之间。");

        var stagingDirectory = Path.Combine(_catalog.AvatarsDirectory, ".staging");
        Directory.CreateDirectory(stagingDirectory);
        var stagingPath = Path.Combine(stagingDirectory, Guid.NewGuid().ToString("N") + ".glb");
        try
        {
            File.Copy(sourcePath, stagingPath, overwrite: false);
            var inspection = GlbAssetInspector.InspectFile(stagingPath);
            if (!inspection.IsValid)
            {
                _log?.Invoke("M6-3 GLB import rejected: " + inspection.Message, null);
                throw new InvalidDataException(inspection.Message);
            }
            if (inspection.RequiresConfirmation && !allowResourceWarnings)
                throw new GlbResourceWarningException(inspection);

            var imported = _catalog.ImportModel(stagingPath, displayName, species, modelLicense);
            _log?.Invoke(
                "M6-3 GLB imported locally: id=" + imported.Id +
                ", " + inspection.MetricsSummary + ".",
                null);
            return imported;
        }
        finally
        {
            try
            {
                if (File.Exists(stagingPath)) File.Delete(stagingPath);
                if (Directory.Exists(stagingDirectory) && Directory.GetFileSystemEntries(stagingDirectory).Length == 0)
                    Directory.Delete(stagingDirectory);
            }
            catch (Exception exception)
            {
                _log?.Invoke("M6-3 could not remove a temporary GLB staging file.", exception);
            }
        }
    }
}
