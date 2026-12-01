using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BichonDesktopPet.App.Services;
using Microsoft.Web.WebView2.Core;

namespace BichonDesktopPet.App.Views;

public partial class ThreeDPreviewWindow : Window
{
    private bool _rendererDisposed;

    public ThreeDPreviewWindow()
    {
        InitializeComponent();
        Dispatcher.UnhandledException += Dispatcher_UnhandledException;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var runtime = WebView2RuntimeProbe.Check();
            RuntimeStatusText.Text = runtime.Message;
            if (!runtime.IsAvailable) return;

            var modelPath = Path.Combine(AppContext.BaseDirectory, "Assets", "3d", "bichon-companion.glb");
            var inspection = GlbAssetInspector.InspectFile(modelPath);
            if (!inspection.IsValid)
            {
                RuntimeStatusText.Text = inspection.Message;
                AppLogger.Log("M6 preview GLB validation failed: " + inspection.Message);
                return;
            }

            var assetDirectory = Path.GetDirectoryName(modelPath);
            if (string.IsNullOrWhiteSpace(assetDirectory) || !Directory.Exists(assetDirectory))
            {
                RuntimeStatusText.Text = "未找到随应用打包的本地 3D 资源目录。";
                AppLogger.Log("M6 preview asset directory is missing.");
                return;
            }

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
            core.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess)
                {
                    RuntimeStatusText.Text = runtime.Message + " · 本地预览页面已加载；请检查模型画面和 WebGL2 交互。";
                }
                else
                {
                    RuntimeStatusText.Text = "本地预览页面加载失败：" + args.WebErrorStatus;
                    AppLogger.Log("M6 preview navigation failed: " + args.WebErrorStatus);
                }
            };
            core.ProcessFailed += (_, args) =>
            {
                RuntimeStatusText.Text = "WebView2 渲染子进程异常：" + args.ProcessFailedKind;
                AppLogger.Log("M6 preview WebView2 process failed: " + args.ProcessFailedKind);
            };

            Renderer.Visibility = Visibility.Visible;
            core.Navigate("https://desktop-pet.local/index.html");
            RuntimeStatusText.Text = runtime.Message + " · GLB 结构检查通过，正在加载本地预览页面。";
        }
        catch (Exception exception)
        {
            ShowInitializationFailure();
            AppLogger.Log("M6 preview initialization failed.", exception);
        }
    }

    private void Dispatcher_UnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (!IsVisible || !Renderer.IsVisible || !IsWebView2Exception(e.Exception)) return;

        e.Handled = true;
        AppLogger.Log("M6 preview WebView2 dispatcher exception was isolated.", e.Exception);
        ShowInitializationFailure();
    }

    private static bool IsWebView2Exception(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var diagnostic = current.ToString();
            if (diagnostic.Contains("Microsoft.Web.WebView2", StringComparison.OrdinalIgnoreCase) ||
                diagnostic.Contains("CoreWebView2", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowInitializationFailure()
    {
        try { Renderer.Visibility = Visibility.Collapsed; }
        catch (Exception exception) { AppLogger.Log("Unable to hide failed M6 preview renderer.", exception); }

        RuntimeStatusText.Text =
            "3D 预览初始化失败，已停止预览组件；桌宠仍会继续运行。请查看本地日志获取异常详情。";
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        Dispatcher.UnhandledException -= Dispatcher_UnhandledException;
        if (_rendererDisposed) return;
        _rendererDisposed = true;

        try { Renderer.CoreWebView2?.Stop(); }
        catch (Exception exception) { AppLogger.Log("M6 preview renderer stop failed.", exception); }

        try { Renderer.Dispose(); }
        catch (Exception exception) { AppLogger.Log("M6 preview renderer disposal failed.", exception); }
    }
}
