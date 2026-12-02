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

            var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "3d");
            var modelPath = Path.Combine(assetDirectory, "runtime", "desktop_pet_runtime_lod0.glb");
            var viewerPath = Path.Combine(assetDirectory, "babylon-preview.html");
            var bundlePath = Path.Combine(assetDirectory, "babylon-viewer.bundle.js");

            var inspection = GlbAssetInspector.InspectFile(modelPath);
            if (!inspection.IsValid)
            {
                RuntimeStatusText.Text = inspection.Message;
                AppLogger.Log("M6 Runtime GLB validation failed: " + inspection.Message);
                return;
            }

            if (!File.Exists(viewerPath) || !File.Exists(bundlePath))
            {
                RuntimeStatusText.Text = "未找到本地 Babylon.js 预览页面或打包文件。请先完成本地渲染器构建。";
                AppLogger.Log("M6 Babylon preview page or bundle is missing.");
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
                    RuntimeStatusText.Text = runtime.Message + " · Babylon.js 页面已加载；请检查 PBR、骨骼、Morph 和动画。";
                }
                else
                {
                    RuntimeStatusText.Text = "本地 Babylon.js 页面加载失败：" + args.WebErrorStatus;
                    AppLogger.Log("M6 Babylon preview navigation failed: " + args.WebErrorStatus);
                }
            };
            core.ProcessFailed += (_, args) =>
            {
                RuntimeStatusText.Text = "WebView2 渲染子进程异常：" + args.ProcessFailedKind;
                AppLogger.Log("M6 Babylon preview WebView2 process failed: " + args.ProcessFailedKind);
            };

            Renderer.Visibility = Visibility.Visible;
            core.Navigate("https://desktop-pet.local/babylon-preview.html");
            RuntimeStatusText.Text = runtime.Message + " · Runtime GLB 结构检查通过，正在加载 Babylon.js 本地渲染器。";
        }
        catch (Exception exception)
        {
            ShowInitializationFailure();
            AppLogger.Log("M6 Babylon preview initialization failed.", exception);
        }
    }

    private void Dispatcher_UnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (!IsVisible || !Renderer.IsVisible || !IsWebView2Exception(e.Exception)) return;

        e.Handled = true;
        AppLogger.Log("M6 Babylon preview WebView2 dispatcher exception was isolated.", e.Exception);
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
        catch (Exception exception) { AppLogger.Log("Unable to hide failed M6 Babylon renderer.", exception); }

        RuntimeStatusText.Text =
            "3D 预览初始化失败，已停止预览组件；桌宠仍会继续运行。请查看本地日志获取异常详情。";
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        Dispatcher.UnhandledException -= Dispatcher_UnhandledException;
        if (_rendererDisposed) return;
        _rendererDisposed = true;

        try { Renderer.CoreWebView2?.Stop(); }
        catch (Exception exception) { AppLogger.Log("M6 Babylon renderer stop failed.", exception); }

        try { Renderer.Dispose(); }
        catch (Exception exception) { AppLogger.Log("M6 Babylon renderer disposal failed.", exception); }
    }
}
