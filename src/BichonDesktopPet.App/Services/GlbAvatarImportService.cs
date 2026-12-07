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

/// <summary>Validates a local GLB in a private staging file before creating or replacing an avatar model.</summary>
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
        bool allowResourceWarnings = false,
        bool modelRightsConfirmed = false)
    {
        return ImportValidated(
            sourcePath,
            allowResourceWarnings,
            modelRightsConfirmed,
            stagingPath => _catalog.ImportModel(stagingPath, displayName, species, modelLicense));
    }

    public AvatarProfile Replace(
        string sourcePath,
        string avatarId,
        string modelLicense,
        bool allowResourceWarnings = false,
        bool modelRightsConfirmed = false)
    {
        if (string.IsNullOrWhiteSpace(avatarId))
            throw new ArgumentException("请选择要更新的本地角色。", nameof(avatarId));

        return ImportValidated(
            sourcePath,
            allowResourceWarnings,
            modelRightsConfirmed,
            stagingPath => _catalog.ReplaceModel(stagingPath, avatarId, modelLicense));
    }

    private AvatarProfile ImportValidated(
        string sourcePath,
        bool allowResourceWarnings,
        bool modelRightsConfirmed,
        Func<string, AvatarProfile> persistModel)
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
        if (!modelRightsConfirmed)
            throw new InvalidOperationException("导入前必须确认你拥有该模型的使用权或已获得作者授权。");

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

            var imported = persistModel(stagingPath);
            _log?.Invoke(
                "M6-3 GLB saved locally: id=" + imported.Id +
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
