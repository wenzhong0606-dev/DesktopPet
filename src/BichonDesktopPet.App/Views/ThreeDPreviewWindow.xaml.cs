using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.Web.WebView2.Core;

namespace BichonDesktopPet.App.Views;

public partial class ThreeDPreviewWindow : Window
{
    private readonly string? _requestedModelPath;
    private readonly string? _userAvatarsDirectory;
    private readonly AvatarCatalogService? _catalog;
    private readonly string? _avatarId;
    private readonly bool _canEditTransform;
    private readonly string _modelSession = Guid.NewGuid().ToString("N");
    private GlbInspectionResult? _glbInspection;
    private CoreWebView2? _core;
    private EventHandler<CoreWebView2NavigationCompletedEventArgs>? _navigationCompletedHandler;
    private EventHandler<CoreWebView2ProcessFailedEventArgs>? _processFailedHandler;
    private bool _rendererDisposed;
    private bool _previewModelReady;
    private bool _updatingTransformControls;
    private int _transformRevision;

    public ThreeDPreviewWindow(
        string? requestedModelPath = null,
        string? userAvatarsDirectory = null,
        AvatarCatalogService? catalog = null,
        string? avatarId = null)
    {
        _requestedModelPath = requestedModelPath;
        _userAvatarsDirectory = userAvatarsDirectory;
        _catalog = catalog;
        _avatarId = avatarId;
        _canEditTransform = !string.IsNullOrWhiteSpace(requestedModelPath) &&
            catalog is not null && !string.IsNullOrWhiteSpace(avatarId);
        InitializeComponent();
        ConfigureTransformControls();
        Dispatcher.UnhandledException += Dispatcher_UnhandledException;
    }

    private void ConfigureTransformControls()
    {
        if (!_canEditTransform)
        {
            TransformPanel.Visibility = Visibility.Collapsed;
            TransformColumn.Width = new GridLength(0);
            return;
        }

        TransformPanel.Visibility = Visibility.Visible;
        TransformColumn.Width = new GridLength(300);
        ScaleSlider.ValueChanged += TransformSlider_ValueChanged;
        OffsetXSlider.ValueChanged += TransformSlider_ValueChanged;
        OffsetYSlider.ValueChanged += TransformSlider_ValueChanged;
        OffsetZSlider.ValueChanged += TransformSlider_ValueChanged;
        RotationYSlider.ValueChanged += TransformSlider_ValueChanged;
        var profile = _catalog!.GetAvatar(_avatarId!);
        var transform = AvatarModelTransformValidator.NormalizeOrDefault(profile?.ModelTransform);
        _updatingTransformControls = true;
        ScaleSlider.Value = transform.Scale;
        OffsetXSlider.Value = transform.OffsetX;
        OffsetYSlider.Value = transform.OffsetY;
        OffsetZSlider.Value = transform.OffsetZ;
        RotationYSlider.Value = transform.RotationYDegrees;
        _updatingTransformControls = false;
        UpdateTransformValueLabels();
        SetTransformControlsEnabled(false);
    }

    private void SetTransformControlsEnabled(bool enabled)
    {
        ScaleSlider.IsEnabled = enabled;
        OffsetXSlider.IsEnabled = enabled;
        OffsetYSlider.IsEnabled = enabled;
        OffsetZSlider.IsEnabled = enabled;
        RotationYSlider.IsEnabled = enabled;
        ResetTransformButton.IsEnabled = enabled;
        SaveTransformButton.IsEnabled = enabled;
    }

    private void UpdateTransformValueLabels()
    {
        ScaleValueText.Text = ScaleSlider.Value.ToString("0.00", CultureInfo.InvariantCulture) + "×";
        OffsetXValueText.Text = OffsetXSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        OffsetYValueText.Text = OffsetYSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        OffsetZValueText.Text = OffsetZSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        RotationYValueText.Text = RotationYSlider.Value.ToString("0", CultureInfo.InvariantCulture) + "°";
    }

    private AvatarModelTransform ReadTransformControls() => new()
    {
        Scale = ScaleSlider.Value,
        OffsetX = OffsetXSlider.Value,
        OffsetY = OffsetYSlider.Value,
        OffsetZ = OffsetZSlider.Value,
        RotationYDegrees = RotationYSlider.Value
    };

    private void TransformSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateTransformValueLabels();
        if (!_updatingTransformControls && _previewModelReady)
            _ = ApplyCurrentTransformAsync();
    }

    private async Task ApplyCurrentTransformAsync(bool resetCamera = false)
    {
        if (!_canEditTransform || !_previewModelReady || _rendererDisposed) return;

        var revision = ++_transformRevision;
        var transform = ReadTransformControls();
        var transformJson = JsonSerializer.Serialize(new
        {
            scale = transform.Scale,
            offsetX = transform.OffsetX,
            offsetY = transform.OffsetY,
            offsetZ = transform.OffsetZ,
            rotationYDegrees = transform.RotationYDegrees
        });
        var script = resetCamera
            ? "window.desktopPet3D?.resetModelTransform?.(" + revision + ");"
            : "window.desktopPet3D?.setModelTransform?.(" + transformJson + ", " + revision + ");";

        try
        {
            await Renderer.ExecuteScriptAsync(script);
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to apply the live GLB preview transform.", exception);
            RuntimeStatusText.Text = "模型预览调整失败；当前修改尚未保存。";
        }
    }

    private async void ResetTransform_Click(object sender, RoutedEventArgs e)
    {
        _updatingTransformControls = true;
        ScaleSlider.Value = 1;
        OffsetXSlider.Value = 0;
        OffsetYSlider.Value = 0;
        OffsetZSlider.Value = 0;
        RotationYSlider.Value = 0;
        _updatingTransformControls = false;
        UpdateTransformValueLabels();
        await ApplyCurrentTransformAsync(resetCamera: true);
        RuntimeStatusText.Text = "已恢复模型自动适配；保存前关闭窗口不会更改角色设置。";
    }

    private void SaveTransform_Click(object sender, RoutedEventArgs e)
    {
        if (!_canEditTransform || !_previewModelReady || _catalog is null || string.IsNullOrWhiteSpace(_avatarId))
            return;

        try
        {
            _catalog.UpdateModelTransform(_avatarId, ReadTransformControls());
            RuntimeStatusText.Text = "设置已保存；关闭预览后会同步当前活动角色，未就绪时在下次成功初始化时应用。原始 GLB 文件未修改。";
            DialogResult = true;
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to save the GLB model transform.", exception);
            RuntimeStatusText.Text = "保存模型显示设置失败：" + exception.Message;
        }
    }

    private void CancelTransform_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var runtime = WebView2RuntimeProbe.Check();
            RuntimeStatusText.Text = runtime.Message;
            if (!runtime.IsAvailable) return;

            var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "3d");
            var isImportedModel = !string.IsNullOrWhiteSpace(_requestedModelPath);
            var modelPath = isImportedModel
                ? Path.GetFullPath(_requestedModelPath!)
                : Path.Combine(assetDirectory, "runtime", "desktop_pet_runtime_lod0.glb");
            var viewerPath = Path.Combine(assetDirectory, "babylon-preview.html");
            var bundlePath = Path.Combine(assetDirectory, "babylon-viewer.bundle.js");
            string? importedModelDirectory = null;

            if (isImportedModel)
            {
                if (string.IsNullOrWhiteSpace(_userAvatarsDirectory))
                    throw new InvalidOperationException("缺少本地角色模型存储目录。");

                var avatarsRoot = Path.GetFullPath(_userAvatarsDirectory);
                var rootPrefix = avatarsRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                if (!modelPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("模型路径不在本地角色库目录内。");

                var relativePath = Path.GetRelativePath(avatarsRoot, modelPath).Replace('\\', '/');
                var segments = relativePath.Split('/');
                if (segments.Length != 2 || !Guid.TryParseExact(segments[0], "N", out _) ||
                    !string.Equals(segments[1], "model.glb", StringComparison.Ordinal))
                    throw new InvalidDataException("模型相对路径格式无效。");

                // Map only the selected avatar directory, never the whole avatar library.
                importedModelDirectory = ImportedRuntimeModel.ResolveDirectory(avatarsRoot, segments[0], modelPath);
            }

            var inspection = GlbAssetInspector.InspectFile(modelPath);
            _glbInspection = inspection;
            if (_canEditTransform)
                ModelCapabilitiesText.Text = FormatModelCapabilities(null);
            if (!inspection.IsValid)
            {
                RuntimeStatusText.Text = inspection.Message;
                if (_canEditTransform)
                    ModelCapabilitiesText.Text = "GLB 结构检查失败：" + inspection.Message;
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
            _core = core;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsWebMessageEnabled = true;
            core.SetVirtualHostNameToFolderMapping(
                "desktop-pet.local", assetDirectory, CoreWebView2HostResourceAccessKind.DenyCors);
            if (importedModelDirectory is not null)
            {
                core.SetVirtualHostNameToFolderMapping(
                    ImportedRuntimeModel.HostName,
                    importedModelDirectory,
                    CoreWebView2HostResourceAccessKind.Allow);
            }

            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += Core_WebResourceRequested;
            core.NavigationStarting += Core_NavigationStarting;
            core.NewWindowRequested += Core_NewWindowRequested;
            core.WebMessageReceived += Core_WebMessageReceived;

            _navigationCompletedHandler = (_, args) =>
            {
                if (args.IsSuccess)
                {
                    RuntimeStatusText.Text = runtime.Message + (isImportedModel
                        ? " · 用户导入模型已加载；请检查材质、骨骼、Morph 和动画。"
                        : " · Babylon.js 页面已加载；请检查 PBR、骨骼、Morph 和动画。") +
                        Environment.NewLine + inspection.MetricsSummary +
                        (inspection.RequiresConfirmation
                            ? Environment.NewLine + inspection.WarningMessage
                            : string.Empty);
                }
                else
                {
                    AppLogger.Log("M6 Babylon preview navigation failed: " + args.WebErrorStatus);
                    ShowInitializationFailure();
                }
            };
            _processFailedHandler = (_, args) =>
            {
                AppLogger.Log("M6 Babylon preview WebView2 process failed: " + args.ProcessFailedKind);
                ShowInitializationFailure();
            };
            core.NavigationCompleted += _navigationCompletedHandler;
            core.ProcessFailed += _processFailedHandler;

            Renderer.Visibility = Visibility.Visible;
            var previewUrl = "https://desktop-pet.local/babylon-preview.html";
            if (isImportedModel)
                previewUrl += "?model=imported&session=" + _modelSession;
            core.Navigate(previewUrl);
            RuntimeStatusText.Text = runtime.Message + (isImportedModel
                ? " · 用户 GLB 结构和资源预算检查通过，正在加载本地预览。"
                : " · Runtime GLB 结构检查通过，正在加载 Babylon.js 本地渲染器。");
        }
        catch (Exception exception)
        {
            ShowInitializationFailure();
            AppLogger.Log("M6 Babylon preview initialization failed.", exception);
        }
    }

    private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!_canEditTransform || _rendererDisposed ||
            !Uri.TryCreate(e.Source, UriKind.Absolute, out var source) ||
            !string.Equals(source.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(source.Host, "desktop-pet.local", StringComparison.OrdinalIgnoreCase) ||
            source.AbsolutePath != "/babylon-preview.html" || !source.IsDefaultPort)
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeElement)) return;
            var type = typeElement.GetString();
            if (string.Equals(type, "modelLoaded", StringComparison.Ordinal))
            {
                _previewModelReady = true;
                SetTransformControlsEnabled(true);
                RuntimeStatusText.Text += Environment.NewLine + "模型已加载。可实时调整缩放、位置和朝向。";
                if (root.TryGetProperty("capabilities", out var capabilities) &&
                    capabilities.ValueKind == JsonValueKind.Object)
                {
                    ModelCapabilitiesText.Text = FormatModelCapabilities(capabilities);
                }
                _ = ApplyCurrentTransformAsync();
            }
            else if (string.Equals(type, "modelLoadFailed", StringComparison.Ordinal))
            {
                _previewModelReady = false;
                SetTransformControlsEnabled(false);
                var message = root.TryGetProperty("message", out var messageElement)
                    ? messageElement.GetString()
                    : null;
                RuntimeStatusText.Text = "模型加载失败，无法调整 Transform。" +
                    (string.IsNullOrWhiteSpace(message) ? string.Empty : Environment.NewLine + message);
                ModelCapabilitiesText.Text = FormatModelCapabilities(null) +
                    Environment.NewLine + "运行时加载失败；以上仅为 GLB 结构检查结果。";
            }
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to process a Babylon preview status message.", exception);
        }
    }

    private string FormatModelCapabilities(JsonElement? runtimeCapabilities)
    {
        var animationNames = new List<string>();
        if (runtimeCapabilities is JsonElement runtime &&
            runtime.ValueKind == JsonValueKind.Object &&
            runtime.TryGetProperty("animations", out var animations) &&
            animations.ValueKind == JsonValueKind.Array)
        {
            foreach (var animation in animations.EnumerateArray())
            {
                if (animation.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(animation.GetString()))
                {
                    animationNames.Add(animation.GetString()!);
                }
            }
        }

        var inspection = _glbInspection;
        var animationCount = inspection?.AnimationCount ?? animationNames.Count;
        var skinCount = inspection?.SkinCount ?? ReadRuntimeInt(runtimeCapabilities, "skinCount");
        var jointCount = inspection?.JointCount ?? ReadRuntimeInt(runtimeCapabilities, "jointCount");
        var morphTargetCount = inspection?.MorphTargetCount ?? ReadRuntimeInt(runtimeCapabilities, "morphTargetCount");
        var hasAnimations = animationCount > 0 || animationNames.Count > 0;
        var hasSkin = skinCount > 0;
        var hasMorphTargets = morphTargetCount > 0;

        var labels = new List<string>();
        if (!hasAnimations && !hasSkin && !hasMorphTargets)
            labels.Add("静态模型");
        if (hasAnimations) labels.Add("带动画模型");
        if (hasSkin) labels.Add("带骨骼模型");
        if (hasMorphTargets) labels.Add("带 Morph 模型");

        var lines = new List<string>
        {
            "能力分类：" + string.Join(" · ", labels)
        };

        if (inspection is not null)
        {
            lines.Add($"GLB 结构：节点 {inspection.NodeCount:N0} · 网格 {inspection.MeshCount:N0}");
            lines.Add($"几何：顶点 {inspection.VertexCount:N0} · 三角面 {inspection.TriangleCount:N0}");
            lines.Add($"动画：{inspection.AnimationCount:N0} 组 · 骨骼：{inspection.SkinCount:N0} 组 / {inspection.JointCount:N0} 关节");
            lines.Add($"Morph targets：{inspection.MorphTargetCount:N0} · 图像：{inspection.ImageCount:N0}");
            lines.Add(
                "资源估算：纹理 " + ToMiB(inspection.EstimatedTextureMemoryBytes) +
                " · 几何 " + ToMiB(inspection.EstimatedGeometryMemoryBytes) +
                " · 合计 " + ToMiB(inspection.EstimatedTotalGraphicsMemoryBytes));
        }

        var runtimeMeshCount = ReadRuntimeInt(runtimeCapabilities, "meshCount", -1);
        var runtimeTextureCount = ReadRuntimeInt(runtimeCapabilities, "textureCount", -1);
        var runtimeVertices = ReadRuntimeInt(runtimeCapabilities, "totalVertices", -1);
        var runtimeTriangles = ReadRuntimeInt(runtimeCapabilities, "triangleCount", -1);
        if (runtimeMeshCount >= 0)
        {
            lines.Add(
                $"Babylon 运行时：网格 {runtimeMeshCount:N0} · 顶点 {runtimeVertices:N0} · " +
                $"三角面 {runtimeTriangles:N0} · 纹理 {runtimeTextureCount:N0}");
        }

        if (animationNames.Count > 0)
            lines.Add("动画组名称：" + string.Join("、", animationNames));
        else if (animationCount > 0)
            lines.Add("动画组名称：运行时未返回名称。");

        return string.Join(Environment.NewLine, lines);
    }

    private static int ReadRuntimeInt(JsonElement? runtimeCapabilities, string propertyName, int fallback = 0)
    {
        if (runtimeCapabilities is not JsonElement runtime ||
            runtime.ValueKind != JsonValueKind.Object ||
            !runtime.TryGetProperty(propertyName, out var value) ||
            !value.TryGetInt32(out var result))
        {
            return fallback;
        }

        return result;
    }

    private static string ToMiB(long bytes) =>
        (bytes / 1024d / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";

    private void Core_WebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var core = sender as CoreWebView2 ?? _core;
        if (core is null) return;
        if (ImportedRuntimeModel.ShouldAllowResourceRequest(
            e.Request.Uri,
            _requestedModelPath is null ? null : _modelSession,
            rendererActive: !_rendererDisposed))
        {
            return;
        }

        e.Response = core.Environment.CreateWebResourceResponse(
            null, 403, "Forbidden", "Content-Type: text/plain");
    }

    private static void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, "desktop-pet.local", StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/babylon-preview.html" || !uri.IsDefaultPort)
        {
            e.Cancel = true;
        }
    }

    private static void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) =>
        e.Handled = true;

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

        DisposeRenderer();
        RuntimeStatusText.Text =
            "3D 预览初始化失败，已停止预览组件；桌宠仍会继续运行。请查看本地日志获取异常详情。";
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        Dispatcher.UnhandledException -= Dispatcher_UnhandledException;
        DisposeRenderer();
    }

    private void DisposeRenderer()
    {
        if (_rendererDisposed) return;
        _rendererDisposed = true;

        var core = _core;
        _core = null;
        if (core is not null)
        {
            core.WebResourceRequested -= Core_WebResourceRequested;
            core.NavigationStarting -= Core_NavigationStarting;
            core.NewWindowRequested -= Core_NewWindowRequested;
            core.WebMessageReceived -= Core_WebMessageReceived;
            if (_navigationCompletedHandler is not null)
                core.NavigationCompleted -= _navigationCompletedHandler;
            if (_processFailedHandler is not null)
                core.ProcessFailed -= _processFailedHandler;
            try { core.Stop(); }
            catch (Exception exception) { AppLogger.Log("M6 Babylon renderer stop failed.", exception); }
        }

        try { Renderer.Dispose(); }
        catch (Exception exception) { AppLogger.Log("M6 Babylon renderer disposal failed.", exception); }
    }
}
