using System;
using System.IO;
using System.Windows;
using BichonDesktopPet.App.Services;
using Microsoft.Web.WebView2.Core;

namespace BichonDesktopPet.App.Views;

public partial class ThreeDPreviewWindow : Window
{
    private bool _rendererDisposed;
    public ThreeDPreviewWindow() => InitializeComponent();

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var runtime = WebView2RuntimeProbe.Check();
        RuntimeStatusText.Text = runtime.Message;
        if (!runtime.IsAvailable) return;

        var modelPath = Path.Combine(AppContext.BaseDirectory, "Assets", "3d", "bichon-companion.glb");
        var inspection = GlbAssetInspector.InspectFile(modelPath);
        if (!inspection.IsValid)
        {
            RuntimeStatusText.Text = inspection.Message;
            AppLogger.Log("M6 preview GLB validation failed.");
            return;
        }

        var assetDirectory = Path.GetDirectoryName(modelPath);
        if (string.IsNullOrWhiteSpace(assetDirectory) || !Directory.Exists(assetDirectory))
        {
            RuntimeStatusText.Text = "未找到随应用打包的本地 3D 资源目录。";
            return;
        }

        try
        {
            await Renderer.EnsureCoreWebView2Async();
            if (_rendererDisposed || !IsLoaded) return;
            var core = Renderer.CoreWebView2
                ?? throw new InvalidOperationException("WebView2 initialization did not produce a CoreWebView2 instance.");
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsWebMessageEnabled = false;
            core.SetVirtualHostNameToFolderMapping(
                "desktop-pet.local", assetDirectory, CoreWebView2HostResourceAccessKind.DenyCors);
            Renderer.Visibility = Visibility.Visible;
            core.Navigate("https://desktop-pet.local/index.html");
            RuntimeStatusText.Text = runtime.Message + " · 本地 GLB 已通过结构检查，正在初始化 WebGL2。";
        }
        catch (Exception)
        {
            Renderer.Visibility = Visibility.Collapsed;
            RuntimeStatusText.Text = "WebView2 或本地 3D 预览初始化失败。现有 PNG 桌宠不受影响；请检查本机 Runtime 和显卡驱动。";
            AppLogger.Log("M6 preview WebView2 initialization failed.");
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        if (_rendererDisposed) return;
        _rendererDisposed = true;
        try { Renderer.CoreWebView2?.Stop(); }
        catch (Exception) { }
        Renderer.Dispose();
    }
}
