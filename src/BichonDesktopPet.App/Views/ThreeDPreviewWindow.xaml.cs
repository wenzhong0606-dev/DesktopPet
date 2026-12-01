using System;
using System.Windows;
using BichonDesktopPet.App.Services;

namespace BichonDesktopPet.App.Views;

public partial class ThreeDPreviewWindow : Window
{
    private bool _rendererDisposed;

    public ThreeDPreviewWindow()
    {
        InitializeComponent();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var status = WebView2RuntimeProbe.Check();
        RuntimeStatusText.Text = status.Message;
        if (!status.IsAvailable)
            return;

        try
        {
            await Renderer.EnsureCoreWebView2Async();
            if (_rendererDisposed || !IsLoaded)
                return;

            var core = Renderer.CoreWebView2
                ?? throw new InvalidOperationException("WebView2 initialization did not produce a CoreWebView2 instance.");

            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsWebMessageEnabled = false;
            core.NavigateToString(
                "<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'>" +
                "<meta name='viewport' content='width=device-width,initial-scale=1'>" +
                "<style>html,body{height:100%;margin:0;background:#0c1118;color:#dce5ef;" +
                "font:15px 'Segoe UI','Microsoft YaHei',sans-serif}" +
                "body{display:grid;place-items:center;text-align:center}" +
                ".panel{max-width:520px;padding:28px;border:1px solid #303b49;border-radius:12px}" +
                "h2{font-size:20px;font-weight:600}p{line-height:1.7;color:#aebdce}</style>" +
                "</head><body><main class='panel'><h2>WebView2 Runtime 已就绪</h2>" +
                "<p>M6-1A 运行时与独立窗口探测成功。下一阶段将加载本地 Babylon.js 和自包含 GLB。</p>" +
                "<p>此预览不访问网络，不修改现有 PNG 桌宠窗口。</p></main></body></html>");
            Renderer.Visibility = Visibility.Visible;
            RuntimeStatusText.Text = status.Message + " · 本地占位页已加载；尚未接入 3D 模型。";
        }
        catch (Exception)
        {
            Renderer.Visibility = Visibility.Collapsed;
            RuntimeStatusText.Text =
                "WebView2 Runtime 检测成功，但预览控件初始化失败。现有 PNG 桌宠不受影响；请查看本地诊断日志。";
            AppLogger.Log("M6 preview WebView2 initialization failed.");
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        if (_rendererDisposed)
            return;

        _rendererDisposed = true;
        try
        {
            Renderer.CoreWebView2?.Stop();
        }
        catch (Exception)
        {
            // The control may not have completed initialization.
        }

        Renderer.Dispose();
    }
}
