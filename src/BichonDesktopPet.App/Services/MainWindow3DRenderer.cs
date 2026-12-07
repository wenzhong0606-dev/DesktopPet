using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using BichonDesktopPet.Core.Models;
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
    private readonly string? _importedModelDirectory;
    private readonly AvatarModelTransform _initialModelTransform;
    private readonly string _modelSession = Guid.NewGuid().ToString("N");
    private int _modelTransformRevision;
    private int _behaviorRevision;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private TaskCompletionSource<bool>? _firstFrame;
    private TaskCompletionSource<bool>? _lodSwitchCompletion;
    private string? _pendingLod;
    private CoreWebView2? _core;
    private readonly DispatcherTimer _contextRecoveryTimer;
    private DateTimeOffset? _contextLostAtUtc;
    private bool _webGlContextRecoveryPending;
    private TimeSpan? _lastHostCpuTime;
    private DateTimeOffset? _lastHostCpuSampleAtUtc;
    private bool _disposed;
    private bool _failureRaised;

    public MainWindow3DRenderer(
        WebView2CompositionControl view,
        string assetDirectory,
        Action<string, Exception?> log,
        string initialLod = "lod0",
        string? importedModelDirectory = null,
        AvatarModelTransform? initialModelTransform = null)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _assetDirectory = Path.GetFullPath(assetDirectory ?? throw new ArgumentNullException(nameof(assetDirectory)));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        if (initialLod is not ("lod0" or "lod1"))
        {
            throw new ArgumentOutOfRangeException(nameof(initialLod), "Only lod0 and lod1 are supported.");
        }
        _initialLod = initialLod;
        _importedModelDirectory = importedModelDirectory;
        _initialModelTransform = AvatarModelTransformValidator.NormalizeOrDefault(initialModelTransform);
        _contextRecoveryTimer = new DispatcherTimer
        {
            Interval = MainWindow3DRecoveryPolicy.ContextRestoreTimeout
        };
        _contextRecoveryTimer.Tick += ContextRecoveryTimer_Tick;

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
        var initializationStopwatch = Stopwatch.StartNew();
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

        var assetValidationStopwatch = Stopwatch.StartNew();
        var modelPaths = _importedModelDirectory is null
            ? new[] { lod0Path, lod1Path }
            : new[] { Path.Combine(_importedModelDirectory, "model.glb") };
        foreach (var modelPath in modelPaths)
        {
            var inspection = _importedModelDirectory is null
                ? GlbAssetInspector.InspectBundledRuntimeAsset(modelPath)
                : GlbAssetInspector.InspectFile(modelPath);
            if (!inspection.IsValid)
            {
                _log("M6-3B GLB validation failed: " + inspection.Message, null);
                return false;
            }
            _log("M6-3B local model inspected: " + inspection.MetricsSummary, null);
        }
        _log("M6-3B local assets validated in " + assetValidationStopwatch.ElapsedMilliseconds + " ms.", null);

        _firstFrame = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var webViewInitializationStopwatch = Stopwatch.StartNew();
            await _view.EnsureCoreWebView2Async().WaitAsync(TimeSpan.FromSeconds(25), initializationToken);
            webViewInitializationStopwatch.Stop();
            _log("M6-2C WebView2 core initialized in " + webViewInitializationStopwatch.ElapsedMilliseconds + " ms.", null);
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
            if (_importedModelDirectory is not null)
                _core.SetVirtualHostNameToFolderMapping(
                    ImportedRuntimeModel.HostName, _importedModelDirectory, CoreWebView2HostResourceAccessKind.Allow);
            _core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            _core.WebResourceRequested += Core_WebResourceRequested;
            _core.NewWindowRequested += Core_NewWindowRequested;
            _core.NavigationStarting += Core_NavigationStarting;
            _core.NavigationCompleted += Core_NavigationCompleted;
            _core.WebMessageReceived += Core_WebMessageReceived;
            _core.ProcessFailed += Core_ProcessFailed;

            var transformJson = JsonSerializer.Serialize(new
            {
                scale = _initialModelTransform.Scale,
                offsetX = _initialModelTransform.OffsetX,
                offsetY = _initialModelTransform.OffsetY,
                offsetZ = _initialModelTransform.OffsetZ,
                rotationYDegrees = _initialModelTransform.RotationYDegrees
            });
            var transformQuery = "&transform=" + Uri.EscapeDataString(transformJson);
            var previewQuery = _importedModelDirectory is null
                ? "?lod=" + _initialLod
                : "?model=imported&session=" + _modelSession;

            var firstFrameStopwatch = Stopwatch.StartNew();
            _core.Navigate("https://" + HostName + "/" + PageName + previewQuery + transformQuery);
            await _firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(45), initializationToken);
            firstFrameStopwatch.Stop();
            initializationStopwatch.Stop();
            _log(
                "M6-2C renderer reached its first frame in " + firstFrameStopwatch.ElapsedMilliseconds +
                " ms after navigation; total initialization=" + initializationStopwatch.ElapsedMilliseconds + " ms.",
                null);
            return true;
        }
        catch (OperationCanceledException) when (_disposed || cancellationToken.IsCancellationRequested)
        {
            initializationStopwatch.Stop();
            _log("M6-2C WebView2/Babylon initialization was cancelled after " + initializationStopwatch.ElapsedMilliseconds + " ms.", null);
            return false;
        }
        catch (Exception exception)
        {
            initializationStopwatch.Stop();
            _log("M6-2C WebView2/Babylon initialization did not reach its first rendered frame after " + initializationStopwatch.ElapsedMilliseconds + " ms.", exception);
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

        if (_disposed || _core is null || _importedModelDirectory is not null) return false;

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

    public async Task SetModelTransformAsync(AvatarModelTransform transform)
    {
        if (_disposed || _core is null) return;

        var normalized = AvatarModelTransformValidator.NormalizeOrDefault(transform);
        var revision = ++_modelTransformRevision;
        var transformJson = JsonSerializer.Serialize(new
        {
            scale = normalized.Scale,
            offsetX = normalized.OffsetX,
            offsetY = normalized.OffsetY,
            offsetZ = normalized.OffsetZ,
            rotationYDegrees = normalized.RotationYDegrees
        });

        try
        {
            await _view.ExecuteScriptAsync(
                "window.desktopPetRuntime?.setModelTransform?.(" + transformJson + ", " + revision + ");");
        }
        catch (Exception exception)
        {
            _log("M7-3 could not apply the saved avatar Transform to the production renderer.", exception);
        }
    }

    public async Task SetBehaviorStateAsync(PetBehaviorState state, AvatarRigProfile? rigProfile)
    {
        if (_disposed || _core is null) return;

        var normalized = AvatarRigProfileValidator.NormalizeOrDefault(rigProfile);
        var revision = Interlocked.Increment(ref _behaviorRevision);
        var payload = JsonSerializer.Serialize(new
        {
            state = state.ToString(),
            revision,
            rigProfile = new
            {
                idleAnimationGroup = normalized.IdleAnimationGroup,
                greetingAnimationGroup = normalized.GreetingAnimationGroup,
                happyAnimationGroup = normalized.HappyAnimationGroup,
                excitedAnimationGroup = normalized.ExcitedAnimationGroup,
                sleepyAnimationGroup = normalized.SleepyAnimationGroup
            }
        });

        try
        {
            await _view.ExecuteScriptAsync(
                "window.desktopPetRuntime?.setBehaviorState?.(" + payload + ");");
        }
        catch (Exception exception)
        {
            _log("M8-3 could not apply the active avatar behavior animation.", exception);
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
            if (string.IsNullOrWhiteSpace(json) || string.Equals(json, "null", StringComparison.Ordinal))
            {
                return null;
            }

            using var runtimeDocument = JsonDocument.Parse(json);
            using var process = Process.GetCurrentProcess();
            var hostSampleAtUtc = DateTimeOffset.UtcNow;
            var hostCpuTime = process.TotalProcessorTime;
            double? cpuPercentOfMachineCapacity = null;
            if (_lastHostCpuTime is { } previousCpuTime &&
                _lastHostCpuSampleAtUtc is { } previousSampleAtUtc)
            {
                var elapsed = hostSampleAtUtc - previousSampleAtUtc;
                var cpuDelta = hostCpuTime - previousCpuTime;
                if (elapsed > TimeSpan.Zero && cpuDelta >= TimeSpan.Zero)
                {
                    cpuPercentOfMachineCapacity = Math.Round(
                        cpuDelta.TotalMilliseconds /
                        (elapsed.TotalMilliseconds * Math.Max(1, Environment.ProcessorCount)) * 100,
                        1);
                }
            }

            _lastHostCpuTime = hostCpuTime;
            _lastHostCpuSampleAtUtc = hostSampleAtUtc;

            return JsonSerializer.Serialize(new
            {
                runtime = runtimeDocument.RootElement,
                host = new
                {
                    workingSetBytes = process.WorkingSet64,
                    privateMemoryBytes = process.PrivateMemorySize64,
                    totalProcessorTimeMs = hostCpuTime.TotalMilliseconds,
                    cpuPercentOfMachineCapacity
                }
            });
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
            !string.Equals(uri.Host, HostName, StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" + PageName || !uri.IsDefaultPort)
        {
            e.Cancel = true;
            SignalFailure("3D 页面尝试访问非本地资源，已阻止导航。");
        }
    }

    private void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) => e.Handled = true;

    private void Core_WebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var core = sender as CoreWebView2 ?? _core;
        if (core is null) return;
        if (ImportedRuntimeModel.ShouldAllowResourceRequest(
            e.Request.Uri,
            _importedModelDirectory is not null ? _modelSession : null,
            rendererActive: !_disposed))
        {
            return;
        }

        e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "Content-Type: text/plain");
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
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var source) ||
            source.Scheme != Uri.UriSchemeHttps || source.Host != HostName ||
            source.AbsolutePath != "/" + PageName || !source.IsDefaultPort)
            return;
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
                    _log("M6-2C Babylon.js runtime initialized.", null);
                    break;
                case "modelLoaded":
                {
                    var loadedLod = root.TryGetProperty("lod", out var loadedLodElement)
                        ? loadedLodElement.GetString() ?? "unknown"
                        : "unknown";
                    var modelLoadMs = root.TryGetProperty("loadMs", out var loadMsElement) && loadMsElement.TryGetInt64(out var parsedLoadMs)
                        ? parsedLoadMs
                        : -1;
                    var meshCount = root.TryGetProperty("meshCount", out var meshCountElement) && meshCountElement.TryGetInt32(out var parsedMeshCount)
                        ? parsedMeshCount
                        : -1;
                    _log(
                        "M6-2C model loaded: lod=" + loadedLod +
                        ", loadMs=" + modelLoadMs +
                        ", meshCount=" + meshCount + ".",
                        null);
                    break;
                }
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
                {
                    var firstFrameMs = root.TryGetProperty("firstFrameMs", out var firstFrameMsElement) &&
                        firstFrameMsElement.TryGetInt64(out var parsedFirstFrameMs)
                        ? parsedFirstFrameMs
                        : -1;
                    _log("M6-2C first visible render frame reported by Babylon after " + firstFrameMs + " ms.", null);
                    _firstFrame?.TrySetResult(true);
                    break;
                }
                case "rendererError":
                    var message = root.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : null;
                    SignalFailure("Babylon.js 渲染失败：" + (string.IsNullOrWhiteSpace(message) ? "未知错误" : message));
                    break;
                case "webglContextLost":
                    StartContextRecovery();
                    break;
                case "webglContextRestored":
                    CompleteContextRecovery();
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

    private void StartContextRecovery()
    {
        if (_disposed || _webGlContextRecoveryPending) return;

        _webGlContextRecoveryPending = true;
        _contextLostAtUtc = DateTimeOffset.UtcNow;
        _contextRecoveryTimer.Interval = MainWindow3DRecoveryPolicy.ContextRestoreTimeout;
        _contextRecoveryTimer.Start();
        _log(
            "M6-2C WebGL context lost; waiting up to " +
            MainWindow3DRecoveryPolicy.ContextRestoreTimeout.TotalSeconds +
            " seconds for browser restoration before falling back to PNG.",
            null);
    }

    private void CompleteContextRecovery()
    {
        if (_disposed || !_webGlContextRecoveryPending) return;

        _contextRecoveryTimer.Stop();
        _webGlContextRecoveryPending = false;
        _contextLostAtUtc = null;
        _log("M6-2C WebGL context restored; keeping the 3D renderer alive.", null);
    }

    private void ContextRecoveryTimer_Tick(object? sender, EventArgs e)
    {
        _contextRecoveryTimer.Stop();
        if (_disposed || !_webGlContextRecoveryPending) return;

        var elapsed = _contextLostAtUtc is { } lostAt
            ? DateTimeOffset.UtcNow - lostAt
            : MainWindow3DRecoveryPolicy.ContextRestoreTimeout;

        if (!MainWindow3DRecoveryPolicy.ShouldFallbackToPng(_disposed, _webGlContextRecoveryPending, elapsed))
        {
            if (_disposed || !_webGlContextRecoveryPending) return;
            _contextRecoveryTimer.Interval = MainWindow3DRecoveryPolicy.ContextRestoreTimeout - elapsed;
            _contextRecoveryTimer.Start();
            return;
        }

        _webGlContextRecoveryPending = false;
        _contextLostAtUtc = null;
        SignalFailure("WebGL 上下文在恢复期限内未能恢复，已切换到 PNG 回退。");
    }

    private void SignalFailure(string reason)
    {
        if (!MainWindow3DRecoveryPolicy.ShouldSignalFailure(_disposed, _failureRaised)) return;
        _contextRecoveryTimer.Stop();
        _webGlContextRecoveryPending = false;
        _contextLostAtUtc = null;
        _failureRaised = true;
        _firstFrame?.TrySetException(new InvalidOperationException(reason));
        RendererFailed?.Invoke(reason);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetimeCancellation.Cancel();
        _contextRecoveryTimer.Stop();
        _contextRecoveryTimer.Tick -= ContextRecoveryTimer_Tick;
        _webGlContextRecoveryPending = false;
        _contextLostAtUtc = null;
        _firstFrame?.TrySetCanceled();
        _lodSwitchCompletion?.TrySetCanceled();
        _lodSwitchCompletion = null;
        _pendingLod = null;

        if (_core is not null)
        {
            try { _core.WebResourceRequested -= Core_WebResourceRequested; _core.NewWindowRequested -= Core_NewWindowRequested; }
            catch (Exception exception) { _log("Unable to detach M6-3B resource filters.", exception); }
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
