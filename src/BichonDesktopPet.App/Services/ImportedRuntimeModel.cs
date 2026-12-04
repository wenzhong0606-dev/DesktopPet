using System;
using System.IO;

namespace BichonDesktopPet.App.Services;

public static class ImportedRuntimeModel
{
    public const string HostName = "desktop-pet-avatars.local";

    public static string ResolveDirectory(string avatarsDirectory, string avatarId, string? modelPath)
    {
        if (!Guid.TryParseExact(avatarId, "N", out _) || string.IsNullOrWhiteSpace(modelPath))
            throw new InvalidDataException("用户 GLB 路径缺失或角色 ID 无效。");
        var root = Path.GetFullPath(avatarsDirectory);
        var directory = Path.Combine(root, avatarId);
        var expected = Path.Combine(directory, "model.glb");
        if (!string.Equals(Path.GetFullPath(modelPath), expected, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(expected))
            throw new InvalidDataException("用户 GLB 不在指定角色目录内。");
        foreach (var path in new[] { root, directory, expected })
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("不允许使用重解析点加载用户 GLB。");
        return directory;
    }

    public static bool ShouldAllowResourceRequest(string url, string? modelSession, bool rendererActive) =>
        rendererActive && IsAllowedResource(url, modelSession);

    public static bool IsAllowedResource(string url, string? modelSession)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme is "data" or "blob") return true;
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
            return false;
        if (uri.Host == "desktop-pet.local") return true;
        return modelSession is not null && Guid.TryParseExact(modelSession, "N", out _) &&
            uri.Host == HostName && uri.AbsolutePath == "/model.glb" &&
            uri.Query == "?session=" + modelSession && uri.Fragment.Length == 0;
    }
}
