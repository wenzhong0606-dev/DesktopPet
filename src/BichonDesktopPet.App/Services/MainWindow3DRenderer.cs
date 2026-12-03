using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BichonDesktopPet.App.Services;

public sealed class MainWindow3DRenderer : IDisposable
{
    private const string HostName = "desktop-pet.local";
    private const string PageName = "desktop-pet-runtime.html";
    private readonly WebView2CompositionControl _view;
    private readonly string _assetDirectory;
    private readonly Action<string, Exception?> _log;
    private readonly string _initialLod;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private TaskCompletionSource<bool>? _firstFrame;
    private TaskCompletionSource<bool>? _lodSwitchCompletion;
    private string? _pendingLod;
    private CoreWebView2? _core;
    private bool _disposed;
    private bool _failureRaised;

    public MainWindow3DRenderer(
        WebView2CompositionControl view,
        string assetDirectory,
        Action<string, Exception?> log,
        string initialLod = "lod0")
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _assetDirectory = Path.GetFullPath(assetDirectory ?? throw new ArgumentNullException(nameof(assetDirectory)));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        if (initialLod is not ("lod0" or "lod1"))
        {
            throw new ArgumentOutOfRangeException(nameof(initialLod), "Only lod0 and lod1 are supported.");
        }
        _initialLod = initialLod;

        // WebView2 supports only fully transparent (alpha 0) or opaque (alpha 255).
        // Set this before CoreWebView2 initialization to avoid an opaque default surface.
        _view.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0, 0, 0, 0);
        _view.UseLayoutRounding = false;
    }

    public event Action<string>? RendererFailed;
    public event Action<string>? LodChanged;
    public event Action<string, string>? LodSwitchFailed;

    public async Task<bool> InitializeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetimeCancellation.Token);
        var initializationToken = linkedCancellation.Token;

        var runtime = WebView2RuntimeProbe.Check();
        if (!runtime.IsAvailable)
        {
            _log("M6-2A WebView2 Runtime unavailable: " + runtime.Message, null);
            return false;
        }

        var pagePath = Path.Combine(_assetDirectory, PageName);
        var bundlePath = Path.Combine(_assetDirectory, "desktop-pet-runtime.bundle.js");
        var lod0Path = Path.Combine(_assetDirectory, "runtime", "desktop_pet_runtime_lod0.glb");
        var lod1Path = Path.Combine(_assetDirectory, "runtime", "desktop_pet_runtime_lod1.glb");
        if (!File.Exists(pagePath) || !File.Exists(bundlePath))
        {
            _log("M6-2A local render-only page or Babylon runtime bundle is missing.", null);
            return false;
        }

        foreach (var modelPath in new[] { lod0Path, lod1Path })
        {
            var inspection = GlbAssetInspector.InspectFile(modelPath);
            if (!inspection.IsValid)
            {
                _log("M6-2A GLB validation failed for '" + Path.GetFileName(modelPath) + "': " + inspection.Message, null);
                return false;
            }
        }

        _firstFrame = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await _view.EnsureCoreWebView2Async().WaitAsync(TimeSpan.FromSeconds(25), initializationToken);
            ObjectDisposedException.ThrowIf(_disposed, this);
            _core = _view.CoreWebView2
                ?? throw new InvalidOperationException("WebView2CompositionControl initialized without a CoreWebView2 instance.");

            var settings = _core.Settings;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsWebMessageEnabled = true;

            _core.SetVirtualHostNameToFolderMapping(
                HostName,
                _assetDirectory,
                CoreWebView2HostResourceAccessKind.DenyCors);
            _core.NavigationStarting += Core_NavigationStarting;
            _core.NavigationCompleted += Core_NavigationCompleted;
            _core.WebMessageReceived += Core_WebMessageReceived;
            _core.ProcessFailed += Core_ProcessFailed;

            _core.Navigate("https://" + HostName + "/" + PageName + "?lod=" + _initialLod);
            await _firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(45), initializationToken);
            return true;
        }
        catch (OperationCanceledException) when (_disposed || cancellationToken.IsCancellationRequested)
        {
            _log("M6-2B WebView2/Babylon initialization was cancelled during renderer shutdown.", null);
            return false;
        }
        catch (Exception exception)
        {
            _log("M6-2B WebView2/Babylon initialization did not reach its first rendered frame.", exception);
            return false;
        }
    }

    public async Task SetActiveAsync(bool active)
    {
        if (_disposed || _core is null) return;
        try
        {
            var value = active ? "true" : "false";
            await _view.ExecuteScriptAsync(
                "window.desktopPetRuntime && window.desktopPetRuntime.setActive(" + value + ");");
        }
        catch (Exception exception)
        {
            _log("M6-2A could not update the Babylon render-loop visibility state.", exception);
            SignalFailure("无法控制 3D 渲染循环。");
        }
    }

    public async Task<bool> SetLodAsync(string lod)
    {
        if (lod is not ("lod0" or "lod1"))
        {
            throw new ArgumentOutOfRangeException(nameof(lod), "Only lod0 and lod1 are supported.");
        }

        if (_disposed || _core is null) return false;

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _lodSwitchCompletion?.TrySetCanceled();
        _pendingLod = lod;
        _lodSwitchCompletion = completion;
        try
        {
            var encodedLod = JsonSerializer.Serialize(lod);
            await _view.ExecuteScriptAsync(
                "void (window.desktopPetRuntime && window.desktopPetRuntime.setLod(" + encodedLod + "));");
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception exception)
        {
            _log("M6-2B could not complete the requested runtime LOD change.", exception);
            SignalFailure("3D 模型 LOD 切换未能完成。");
            return false;
        }
        finally
        {
            if (ReferenceEquals(_lodSwitchCompletion, completion))
            {
                _lodSwitchCompletion = null;
                _pendingLod = null;
            }
        }
    }

    public async Task SetCameraAlphaAsync(double alpha)
    {
        var normalizedAlpha = MainWindow3DRotationMath.Normalize(alpha);
        if (_disposed || _core is null) return;

        try
        {
            var encodedAlpha = JsonSerializer.Serialize(normalizedAlpha);
            await _view.ExecuteScriptAsync(
                "window.desktopPetRuntime && window.desktopPetRuntime.setCameraAlpha(" + encodedAlpha + ");");
        }
        catch (Exception exception)
        {
            _log("M6-2B could not update the 3D viewing angle.", exception);
        }
    }

    public async Task<string?> GetDiagnosticsJsonAsync()
    {
        if (_disposed || _core is null) return null;
        try
        {
            var encodedResult = await _view.ExecuteScriptAsync(
                "JSON.stringify(window.desktopPetRuntime?.getDiagnostics?.() ?? null);");
            var json = JsonSerializer.Deserialize<string>(encodedResult);
            return string.Equals(json, "null", StringComparison.Ordinal) ? null : json;
        }
        catch (Exception exception)
        {
            _log("M6-2B could not read local Babylon runtime diagnostics.", exception);
            return null;
        }
    }

    private void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, HostName, StringComparison.OrdinalIgnoreCase))
        {
            e.Cancel = true;
            SignalFailure("3D 页面尝试访问非本地资源，已阻止导航。");
        }
    }

    private void Core_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            SignalFailure("本地 3D 页面导航失败：" + e.WebErrorStatus);
        }
    }

    private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_disposed) return;
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("protocolVersion", out var version) || version.GetInt32() != 1 ||
                !root.TryGetProperty("type", out var typeElement))
            {
                SignalFailure("3D 页面消息协议无效。");
                return;
            }

            var type = typeElement.GetString();
            switch (type)
            {
                case "rendererReady":
                case "modelLoaded":
                    break;
                case "lodChanged":
                {
                    var changedLod = root.TryGetProperty("lod", out var changedLodElement)
                        ? changedLodElement.GetString()
                        : null;
                    var resolvedLod = changedLod ?? "unknown";
                    _log("M6-2B runtime switched to " + resolvedLod + ".", null);
                    if (string.Equals(_pendingLod, resolvedLod, StringComparison.Ordinal))
                    {
                        _lodSwitchCompletion?.TrySetResult(true);
                    }
                    LodChanged?.Invoke(resolvedLod);
                    break;
                }
                case "lodSwitchFailed":
                {
                    var failedLod = root.TryGetProperty("lod", out var failedLodElement)
                        ? failedLodElement.GetString()
                        : null;
                    var lodError = root.TryGetProperty("message", out var lodErrorElement)
                        ? lodErrorElement.GetString()
                        : null;
                    var resolvedFailedLod = failedLod ?? "unknown";
                    var resolvedLodError = lodError ?? "unknown error";
                    _log("M6-2B LOD switch failed for " + resolvedFailedLod + ": " + resolvedLodError, null);
                    if (string.Equals(_pendingLod, resolvedFailedLod, StringComparison.Ordinal))
                    {
                        _lodSwitchCompletion?.TrySetResult(false);
                    }
                    LodSwitchFailed?.Invoke(resolvedFailedLod, resolvedLodError);
                    break;
                }
                case "firstFrameRendered":
                    _firstFrame?.TrySetResult(true);
                    break;
                case "rendererError":
                    var message = root.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : null;
                    SignalFailure("Babylon.js 渲染失败：" + (string.IsNullOrWhiteSpace(message) ? "未知错误" : message));
                    break;
                case "webglContextLost":
                    SignalFailure("WebGL 上下文丢失。");
                    break;
                default:
                    SignalFailure("3D 页面发送了未知消息类型。");
                    break;
            }
        }
        catch (Exception exception)
        {
            _log("M6-2A rejected an invalid renderer message.", exception);
            SignalFailure("3D 页面消息解析失败。");
        }
    }

    private void Core_ProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        SignalFailure("WebView2 渲染进程失败：" + e.ProcessFailedKind);
    }

    private void SignalFailure(string reason)
    {
        if (_disposed || _failureRaised) return;
        _failureRaised = true;
        _firstFrame?.TrySetException(new InvalidOperationException(reason));
        RendererFailed?.Invoke(reason);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetimeCancellation.Cancel();
        _firstFrame?.TrySetCanceled();
        _lodSwitchCompletion?.TrySetCanceled();
        _lodSwitchCompletion = null;
        _pendingLod = null;

        if (_core is not null)
        {
            try { _core.WebMessageReceived -= Core_WebMessageReceived; }
            catch (Exception exception) { _log("Unable to detach M6-2A WebMessageReceived.", exception); }
            try { _core.NavigationStarting -= Core_NavigationStarting; }
            catch (Exception exception) { _log("Unable to detach M6-2A NavigationStarting.", exception); }
            try { _core.NavigationCompleted -= Core_NavigationCompleted; }
            catch (Exception exception) { _log("Unable to detach M6-2A NavigationCompleted.", exception); }
            try { _core.ProcessFailed -= Core_ProcessFailed; }
            catch (Exception exception) { _log("Unable to detach M6-2A ProcessFailed.", exception); }
            try { _ = _view.ExecuteScriptAsync("window.desktopPetRuntime && window.desktopPetRuntime.dispose();"); }
            catch (Exception exception) { _log("M6-2A JavaScript dispose request failed.", exception); }
            try { _core.Stop(); }
            catch (Exception exception) { _log("M6-2A WebView2 stop failed.", exception); }
        }

        try { _view.Dispose(); }
        catch (Exception exception) { _log("M6-2B WebView2CompositionControl disposal failed.", exception); }
        _core = null;
        _lifetimeCancellation.Dispose();
    }
}
