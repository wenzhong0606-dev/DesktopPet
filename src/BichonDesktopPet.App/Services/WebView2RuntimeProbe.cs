using System;
using Microsoft.Web.WebView2.Core;

namespace BichonDesktopPet.App.Services;

public sealed record WebView2RuntimeStatus(bool IsAvailable, string? Version, string Message);

public static class WebView2RuntimeProbe
{
    public static WebView2RuntimeStatus Check(Func<string>? getVersion = null)
    {
        try
        {
            var version = (getVersion ?? (() => CoreWebView2Environment.GetAvailableBrowserVersionString()))();
            if (string.IsNullOrWhiteSpace(version))
                return new WebView2RuntimeStatus(false, null, "未检测到可用的 WebView2 Runtime。现有图片桌宠不受影响。");

            return new WebView2RuntimeStatus(true, version, $"WebView2 Runtime 已就绪：{version}");
        }
        catch (Exception)
        {
            return new WebView2RuntimeStatus(false, null,
                "未检测到可用的 WebView2 Runtime，或运行时初始化失败。现有图片桌宠不受影响；请离线安装受支持的 WebView2 Runtime 后重试。");
        }
    }
}
