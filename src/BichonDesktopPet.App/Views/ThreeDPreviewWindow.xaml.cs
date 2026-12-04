using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using SelectionChangedEventArgs = System.Windows.Controls.SelectionChangedEventArgs;
using WpfButton = System.Windows.Controls.Button;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfComboBoxItem = System.Windows.Controls.ComboBoxItem;
using WpfBrushes = System.Windows.Media.Brushes;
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
    private bool _updatingRigProfileControls;
    private AvatarRigProfile _initialRigProfile = new();
    private string[] _availableAnimationGroups = [];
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
        _initialRigProfile = AvatarRigProfileValidator.NormalizeOrDefault(profile?.RigProfile);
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
        SetRigProfileControlsEnabled(enabled);
    }

    private WpfComboBox GetRigProfileCombo(string state) => state switch
    {
        "Idle" => IdleAnimationComboBox,
        "Greeting" => GreetingAnimationComboBox,
        "Happy" => HappyAnimationComboBox,
        "Excited" => ExcitedAnimationComboBox,
        "Sleepy" => SleepyAnimationComboBox,
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    private WpfButton GetRigProfilePreviewButton(string state) => state switch
    {
        "Idle" => IdlePreviewButton,
        "Greeting" => GreetingPreviewButton,
        "Happy" => HappyPreviewButton,
        "Excited" => ExcitedPreviewButton,
        "Sleepy" => SleepyPreviewButton,
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    private static string ReadSelectedAnimationGroup(WpfComboBox combo) =>
        (combo.SelectedItem as WpfComboBoxItem)?.Tag as string ?? string.Empty;

    private void PopulateRigProfileCombo(WpfComboBox combo, string selectedName)
    {
        combo.Items.Clear();
        combo.Items.Add(new WpfComboBoxItem { Content = "未映射", Tag = string.Empty });
        foreach (var name in _availableAnimationGroups)
            combo.Items.Add(new WpfComboBoxItem { Content = name, Tag = name });

        if (!string.IsNullOrWhiteSpace(selectedName) &&
            !_availableAnimationGroups.Contains(selectedName, StringComparer.Ordinal))
        {
            combo.Items.Add(new WpfComboBoxItem
            {
                Content = "缺失映射：" + selectedName,
                Tag = selectedName,
                Foreground = WpfBrushes.OrangeRed
            });
        }

        combo.SelectedItem = combo.Items
            .OfType<WpfComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag as string, selectedName, StringComparison.Ordinal))
            ?? combo.Items[0];
    }

    private void ConfigureRigProfileControls(string[] animationNames)
    {
        _availableAnimationGroups = animationNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        _updatingRigProfileControls = true;
        PopulateRigProfileCombo(IdleAnimationComboBox, _initialRigProfile.IdleAnimationGroup);
        PopulateRigProfileCombo(GreetingAnimationComboBox, _initialRigProfile.GreetingAnimationGroup);
        PopulateRigProfileCombo(HappyAnimationComboBox, _initialRigProfile.HappyAnimationGroup);
        PopulateRigProfileCombo(ExcitedAnimationComboBox, _initialRigProfile.ExcitedAnimationGroup);
        PopulateRigProfileCombo(SleepyAnimationComboBox, _initialRigProfile.SleepyAnimationGroup);
        _updatingRigProfileControls = false;

        UpdateRigProfileStatus();
        UpdateRigProfilePreviewButtons();
    }

    private void UpdateRigProfileStatus()
    {
        var selectedMappings = new[]
        {
            ReadSelectedAnimationGroup(IdleAnimationComboBox),
            ReadSelectedAnimationGroup(GreetingAnimationComboBox),
            ReadSelectedAnimationGroup(HappyAnimationComboBox),
            ReadSelectedAnimationGroup(ExcitedAnimationComboBox),
            ReadSelectedAnimationGroup(SleepyAnimationComboBox)
        }.Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
        var missing = selectedMappings
            .Where(name => !_availableAnimationGroups.Contains(name, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        RigProfileStatusText.Text = missing.Length > 0
            ? "当前选择中有模型不存在的旧映射（以红色保留，不会自动清除）：" + string.Join("、", missing)
            : _availableAnimationGroups.Length == 0
                ? "此模型没有动画组；可以清除旧映射，生产角色将保持静止。"
                : $"检测到 {_availableAnimationGroups.Length} 个动画组。选择后可试听；未映射状态不会被自动猜测。";
    }

    private void SetRigProfileControlsEnabled(bool enabled)
    {
        IdleAnimationComboBox.IsEnabled = enabled;
        GreetingAnimationComboBox.IsEnabled = enabled;
        HappyAnimationComboBox.IsEnabled = enabled;
        ExcitedAnimationComboBox.IsEnabled = enabled;
        SleepyAnimationComboBox.IsEnabled = enabled;
        UpdateRigProfilePreviewButtons();
    }

    private void UpdateRigProfilePreviewButtons()
    {
        foreach (var state in new[] { "Idle", "Greeting", "Happy", "Excited", "Sleepy" })
        {
            var name = ReadSelectedAnimationGroup(GetRigProfileCombo(state));
            GetRigProfilePreviewButton(state).IsEnabled =
                _previewModelReady && _availableAnimationGroups.Contains(name, StringComparer.Ordinal);
        }
    }

    private AvatarRigProfile ReadRigProfileControls() => new()
    {
        IdleAnimationGroup = ReadSelectedAnimationGroup(IdleAnimationComboBox),
        GreetingAnimationGroup = ReadSelectedAnimationGroup(GreetingAnimationComboBox),
        HappyAnimationGroup = ReadSelectedAnimationGroup(HappyAnimationComboBox),
        ExcitedAnimationGroup = ReadSelectedAnimationGroup(ExcitedAnimationComboBox),
        SleepyAnimationGroup = ReadSelectedAnimationGroup(SleepyAnimationComboBox)
    };

    private void RigProfileSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingRigProfileControls)
        {
            UpdateRigProfileStatus();
            UpdateRigProfilePreviewButtons();
        }
    }

    private async void PreviewRigProfileAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (!_previewModelReady || _rendererDisposed || sender is not WpfButton button ||
            button.Tag is not string state)
            return;

        var animationName = ReadSelectedAnimationGroup(GetRigProfileCombo(state));
        if (string.IsNullOrWhiteSpace(animationName) ||
            !_availableAnimationGroups.Contains(animationName, StringComparer.Ordinal))
        {
            RigProfileStatusText.Text = "请先为该状态选择当前模型中存在的动画组。";
            return;
        }

        try
        {
            var encodedName = JsonSerializer.Serialize(animationName);
            var result = await Renderer.ExecuteScriptAsync(
                "window.desktopPet3D?.selectAnimation?.(" + encodedName + ");");
            if (string.Equals(result, "false", StringComparison.OrdinalIgnoreCase))
                RigProfileStatusText.Text = "预览器未能播放所选动画组，请重新加载模型后再试。";
            else
                RuntimeStatusText.Text = $"正在试听 {state} 映射：{animationName}。试听不会保存设置。";
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to audition a mapped GLB animation group.", exception);
            RigProfileStatusText.Text = "试听失败；动作映射尚未保存。";
        }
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
            _catalog.UpdateModelPresentation(_avatarId, ReadTransformControls(), ReadRigProfileControls());
            RuntimeStatusText.Text = "模型显示设置与五种行为动作映射已一起保存；原始 GLB 文件未修改。";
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
                ModelCapabilitiesText.Text = ModelCapabilitySummaryFormatter.Format(_glbInspection, null);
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
                    ModelCapabilitiesText.Text = ModelCapabilitySummaryFormatter.Format(_glbInspection, capabilities);
                    var animationNames = capabilities.TryGetProperty("animations", out var animations) &&
                        animations.ValueKind == JsonValueKind.Array
                        ? animations.EnumerateArray()
                            .Where(item => item.ValueKind == JsonValueKind.String)
                            .Select(item => item.GetString() ?? string.Empty)
                            .ToArray()
                        : Array.Empty<string>();
                    ConfigureRigProfileControls(animationNames);
                }
                else
                {
                    ConfigureRigProfileControls(Array.Empty<string>());
                }
                _ = ApplyCurrentTransformAsync();
            }
            else if (string.Equals(type, "modelLoadFailed", StringComparison.Ordinal))
            {
                _previewModelReady = false;
                SetTransformControlsEnabled(false);
                RigProfileStatusText.Text = "模型加载失败，无法读取动画组或试听动作。";
                var message = root.TryGetProperty("message", out var messageElement)
                    ? messageElement.GetString()
                    : null;
                RuntimeStatusText.Text = "模型加载失败，无法调整 Transform。" +
                    (string.IsNullOrWhiteSpace(message) ? string.Empty : Environment.NewLine + message);
                ModelCapabilitiesText.Text = ModelCapabilitySummaryFormatter.Format(_glbInspection, null) +
                    Environment.NewLine + "运行时加载失败；以上仅为 GLB 结构检查结果。";
            }
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to process a Babylon preview status message.", exception);
        }
    }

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
