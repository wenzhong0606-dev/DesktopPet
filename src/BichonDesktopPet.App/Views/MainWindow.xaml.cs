using System;
using System.ComponentModel;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.AI;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

namespace BichonDesktopPet.App.Views;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly AvatarCatalogService _avatarCatalogService;
    private readonly CompanionIdentityStore _companionIdentityStore;
    private readonly ChatHistoryStore _chatHistoryStore;
    private PersonalityGrowthStore? _growthStore;
    private readonly SnowAnimationService _snowAnimation;
    private readonly AudioService _audioService = new();
    private readonly PetBehaviorEngine _behaviorEngine = new();
    private readonly ProactiveCarePolicy _carePolicy = new();
    private readonly CompanionMemoryStore _careMemoryStore;
    private bool _careMemoryReady;
    private readonly ActivityRhythmEngine _activityRhythmEngine = new();
    private readonly WindowsActivityMonitor _activityMonitor = new();
    private readonly System.Diagnostics.Stopwatch _activityClock = System.Diagnostics.Stopwatch.StartNew();
    private readonly DateTimeOffset _activityClockOrigin = DateTimeOffset.UtcNow;
    private TimeSpan? _lastActivitySampleElapsed;
    private readonly HttpClient _careHttpClient;
    private readonly IIpLocationProvider _ipLocationService;
    private readonly IWeatherProvider? _weatherService;
    private readonly NetworkPrivacyInspector _networkPrivacyInspector = new();
    private readonly WeatherReminderPolicy _weatherReminderPolicy = new();
    private TimeSpan? _lastWeatherRefreshElapsed;
    private bool _weatherRefreshInProgress;
    private bool _weatherRefreshPending;
    private CancellationTokenSource? _weatherRefreshCancellation;
    private readonly PetBehaviorPresentationResolver _behaviorPresentationResolver = new();
    private readonly PetBehaviorAnimationService _behaviorAnimation;
    private readonly DispatcherTimer _behaviorTimer;
    private readonly DispatcherTimer _mainWindow3DDiagnosticsTimer;
    private bool _mainWindow3DDiagnosticsInProgress;
    private readonly PetClickGestureRecognizer _clickGestureRecognizer;
    private readonly DispatcherTimer _clickGestureTimer;
    private SettingsWindow? _settingsWindow;
    private AvatarManagerWindow? _avatarManagerWindow;
    private ChatWindow? _chatWindow;
    private ThreeDPreviewWindow? _threeDPreviewWindow;
    private readonly bool _mainWindow3DAssetsAvailable;
    private readonly bool _mainWindow3DEnabled;
    private MainWindow3DRenderer? _mainWindow3DRenderer;
    private Action<string>? _mainWindow3DRendererFailedHandler;
    private Action<string>? _mainWindow3DRendererLodChangedHandler;
    private Action<string, string>? _mainWindow3DRendererLodSwitchFailedHandler;
    private bool _mainWindow3DInitializationStarted;
    private bool _mainWindow3DReady;
    private bool _mainWindow3DFailed;
    private PetSettings _settings = new();
    private CompanionIdentity? _activeCompanion;
    private bool _chatHistoryReady;
    private bool _allowExit;
    private bool _petImageLoaded;
    private bool _dragCandidate;
    private bool _wasDragged;
    private WpfPoint _mouseDownPosition;
    private bool _mainWindow3DRotationGesture;
    private double _lastRotationPointerX;
    private double _mainWindow3DCameraAlpha = MainWindow3DRotationMath.DefaultCameraAlpha;

    public MainWindow()
    {
        InitializeComponent();
        var mainWindow3DAssetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "3d");
        _mainWindow3DAssetsAvailable = MainWindow3DFeatureGate.HasRuntimeAssets(mainWindow3DAssetDirectory);
        _mainWindow3DEnabled = _mainWindow3DAssetsAvailable && MainWindow3DFeatureGate.IsEnabled(
            Environment.GetEnvironmentVariable(MainWindow3DFeatureGate.EnvironmentVariable));
        if (_mainWindow3DEnabled)
        {
            AppLogger.Log("M6-2B transparent MainWindow 3D renderer enabled because local runtime and GLB assets are available.");
        }
        else if (!_mainWindow3DAssetsAvailable)
        {
            AppLogger.Log("M6-2B local 3D runtime/model assets are unavailable; PNG remains the default display.");
        }
        else
        {
            AppLogger.Log("M6-2B MainWindow 3D renderer was explicitly disabled by environment configuration.");
        }

        var previewEnabled = ThreeDPreviewFeatureGate.IsEnabled(
            Environment.GetEnvironmentVariable("BICHON_M6_3D_PREVIEW"));
        ThreeDPreviewMenuItem.Visibility = previewEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (previewEnabled)
        {
            AppLogger.Log("M6 3D preview menu enabled by explicit environment flag.");
        }
        _settingsService = new SettingsService(log: AppLogger.Log);
        var userDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BichonDesktopPet");
        _avatarCatalogService = new AvatarCatalogService(
            Path.Combine(AppContext.BaseDirectory, "Assets"),
            userDataDirectory,
            AppLogger.Log);
        var companionDatabasePath = Path.Combine(userDataDirectory, "companions.db");
        _companionIdentityStore = new CompanionIdentityStore(companionDatabasePath);
        _chatHistoryStore = new ChatHistoryStore(companionDatabasePath);
        _careMemoryStore = new CompanionMemoryStore(companionDatabasePath);
        _careHttpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate }) { Timeout = TimeSpan.FromSeconds(35) };
        _ipLocationService = new UnavailableIpLocationProvider();
        try { _weatherService = QWeatherForecastClient.FromEnvironment(_careHttpClient); }
        catch (ArgumentException) { _weatherService = null; AppLogger.Log("Invalid domestic weather configuration."); }
        _snowAnimation = new SnowAnimationService(SnowCanvas);
        _behaviorAnimation = new PetBehaviorAnimationService(PetRotate, PetScale, PetTranslate);
        _behaviorTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _behaviorTimer.Tick += BehaviorTimer_Tick;
        StateChanged += Window_StateChanged;

        var doubleClickInterval = TimeSpan.FromMilliseconds(
            Math.Max(1, System.Windows.Forms.SystemInformation.DoubleClickTime));
        _clickGestureRecognizer = new PetClickGestureRecognizer(
            doubleClickInterval,
            Math.Max(1, System.Windows.Forms.SystemInformation.DoubleClickSize.Width),
            Math.Max(1, System.Windows.Forms.SystemInformation.DoubleClickSize.Height));
        _clickGestureTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = doubleClickInterval
        };
        _clickGestureTimer.Tick += ClickGestureTimer_Tick;
        _mainWindow3DDiagnosticsTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(60)
        };
        _mainWindow3DDiagnosticsTimer.Tick += MainWindow3DDiagnosticsTimer_Tick;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = _settingsService.Load();
        _carePolicy.Restore(_settings.CareDeliveryHistoryUtc, DateTimeOffset.UtcNow);
        _avatarCatalogService.Load();

        var activeAvatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
        var activeAvatarNeedsReset = activeAvatar is null ||
            (!activeAvatar.IsBuiltIn && !activeAvatar.Has3DModel &&
             _avatarCatalogService.ResolveImagePath(activeAvatar.Id) is null);

        if (activeAvatarNeedsReset)
        {
            _settings.ActiveAvatarId = AvatarCatalogService.DefaultAvatarId;
        }

        InitializeCompanionIdentities();
        try { _careMemoryStore.Initialize(); _careMemoryReady = true; }
        catch (Exception exception) { AppLogger.Log("Care memory initialization failed.", exception); }
        Topmost = _settings.AlwaysOnTop;

        var workArea = SystemParameters.WorkArea;
        Left = Clamp(_settings.WindowLeft ?? workArea.Right - Width - 24, workArea.Left, workArea.Right - Width);
        Top = Clamp(_settings.WindowTop ?? workArea.Bottom - Height - 24, workArea.Top, workArea.Bottom - Height);

        if (activeAvatarNeedsReset)
        {
            SaveSettings();
        }

        UpdateMainWindowDisplayMenu();
        LoadPetImage();
        _ = TryInitializeMainWindow3DAsync();
        _snowAnimation.SetEnabled(_settings.SnowEnabled);
        SetLightsEnabled(_settings.DecorativeLightsEnabled);

        if (_settings.MusicEnabled)
        {
            try
            {
                if (!_audioService.SetEnabled(true))
                {
                    _settings.MusicEnabled = false;
                    AppLogger.Log("Saved music preference could not be restored because the audio asset is unavailable.");
                    SaveSettings();
                }
            }
            catch (Exception exception)
            {
                _settings.MusicEnabled = false;
                AppLogger.Log("Saved music preference could not be restored.", exception);
                SaveSettings();
            }
        }

        ApplyBehavior(_behaviorEngine.Start(DateTimeOffset.UtcNow));
        _behaviorTimer.Start();
        if (_settings.WeatherRemindersEnabled)
        {
            _ = RefreshWeatherAsync(forceLocationRefresh: false);
        }
    }

    private async Task TryInitializeMainWindow3DAsync()
    {
        if (_allowExit || _mainWindow3DInitializationStarted || !ShouldShowMainWindow3D())
            return;

        _mainWindow3DInitializationStarted = true;
        ApplyMainWindow3DPresentation();
        MainWindow3DRenderer? renderer = null;
        var avatarId = _settings.ActiveAvatarId;
        try
        {
            var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "3d");
            var activeAvatar = _avatarCatalogService.GetAvatar(avatarId);
            var initialModelTransform = AvatarModelTransformValidator.NormalizeOrDefault(activeAvatar?.ModelTransform);
            var initialLod = MainWindow3DFeatureGate.ResolveInitialLod(
                Environment.GetEnvironmentVariable(MainWindow3DFeatureGate.InitialLodEnvironmentVariable));
            string? importedModelDirectory = null;
            if (!IsBuiltInBichonActive())
            {
                var modelPath = _avatarCatalogService.ResolveModelPath(avatarId);
                importedModelDirectory = ImportedRuntimeModel.ResolveDirectory(
                    _avatarCatalogService.AvatarsDirectory, avatarId, modelPath);
            }

            var surface = new Microsoft.Web.WebView2.Wpf.WebView2CompositionControl
            {
                Width = 260,
                Height = 333,
                Background = System.Windows.Media.Brushes.Transparent,
                IsHitTestVisible = false,
                UseLayoutRounding = false
            };
            Character3DSurfaceHost.Children.Add(surface);
            Character3DSurfaceHost.Visibility = Visibility.Visible;
            Character3DSurfaceHost.Opacity = 0;
            renderer = new MainWindow3DRenderer(
                surface, assetDirectory, AppLogger.Log, initialLod, importedModelDirectory, initialModelTransform);
            _mainWindow3DRenderer = renderer;
            _mainWindow3DRendererFailedHandler = reason => MainWindow3DRenderer_RendererFailed(renderer, reason);
            _mainWindow3DRendererLodChangedHandler = lod => MainWindow3DRenderer_LodChanged(renderer, lod);
            _mainWindow3DRendererLodSwitchFailedHandler =
                (lod, reason) => MainWindow3DRenderer_LodSwitchFailed(renderer, lod, reason);
            renderer.RendererFailed += _mainWindow3DRendererFailedHandler;
            renderer.LodChanged += _mainWindow3DRendererLodChangedHandler;
            renderer.LodSwitchFailed += _mainWindow3DRendererLodSwitchFailedHandler;

            var ready = await renderer.InitializeAsync();
            if (_allowExit || !IsLoaded || !ReferenceEquals(_mainWindow3DRenderer, renderer))
                return;

            if (!ready)
            {
                FailMainWindow3D("3D 渲染器未能完成首帧初始化。");
                return;
            }

            _mainWindow3DReady = true;
            // Re-read after the asynchronous renderer initialization so a transform saved
            // while WebView2 was starting cannot be overwritten by an older snapshot.
            var latestAvatar = _avatarCatalogService.GetAvatar(avatarId);
            await renderer.SetModelTransformAsync(latestAvatar?.ModelTransform ?? initialModelTransform);
            if (_allowExit || !IsLoaded || !ReferenceEquals(_mainWindow3DRenderer, renderer) ||
                !string.Equals(avatarId, _settings.ActiveAvatarId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await renderer.SetBehaviorStateAsync(_behaviorEngine.CurrentState, latestAvatar?.RigProfile);
            if (_allowExit || !IsLoaded || !ReferenceEquals(_mainWindow3DRenderer, renderer) ||
                !string.Equals(avatarId, _settings.ActiveAvatarId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ApplyMainWindow3DPresentation();
            var diagnostics = await renderer.GetDiagnosticsJsonAsync();
            if (ReferenceEquals(_mainWindow3DRenderer, renderer) && !string.IsNullOrWhiteSpace(diagnostics))
                AppLogger.LogPerformanceSnapshot("M6-3B initial runtime/host diagnostics: " + diagnostics);
        }
        catch (Exception exception)
        {
            if (_allowExit || !string.Equals(avatarId, _settings.ActiveAvatarId, StringComparison.OrdinalIgnoreCase) ||
                (renderer is not null && !ReferenceEquals(_mainWindow3DRenderer, renderer)))
                return;
            AppLogger.Log("M6-3B MainWindow 3D initialization failed; image fallback remains active.", exception);
            FailMainWindow3D("3D 渲染初始化异常。");
        }
    }

    private async Task ApplyAvatarModelTransformAsync(
        string avatarId,
        AvatarModelTransform transform,
        AvatarRigProfile? rigProfile)
    {
        if (!string.Equals(avatarId, _settings.ActiveAvatarId, StringComparison.OrdinalIgnoreCase))
            return;

        var renderer = _mainWindow3DRenderer;
        if (!_mainWindow3DReady || renderer is null) return;
        await renderer.SetModelTransformAsync(transform);
        await renderer.SetBehaviorStateAsync(_behaviorEngine.CurrentState, rigProfile);
    }

    private async Task RefreshActiveAvatarModelAsync(string avatarId)
    {
        if (!string.Equals(avatarId, _settings.ActiveAvatarId, StringComparison.OrdinalIgnoreCase))
            return;

        ResetMainWindow3D();
        LoadPetImage();
        ApplyMainWindow3DPresentation();
        await TryInitializeMainWindow3DAsync();
    }

    private void ResetMainWindow3D()
    {
        _mainWindow3DDiagnosticsTimer.Stop();
        EndMainWindow3DRotationGesture();
        _mainWindow3DReady = false;
        _mainWindow3DInitializationStarted = false;
        _mainWindow3DFailed = false;
        _mainWindow3DCameraAlpha = MainWindow3DRotationMath.DefaultCameraAlpha;
        Character3DSurfaceHost.Opacity = 0;
        Character3DSurfaceHost.Visibility = Visibility.Collapsed;
        ThreeDLoadingOverlay.Visibility = Visibility.Collapsed;
        var renderer = _mainWindow3DRenderer;
        _mainWindow3DRenderer = null;
        if (renderer is not null)
        {
            if (_mainWindow3DRendererFailedHandler is not null)
                renderer.RendererFailed -= _mainWindow3DRendererFailedHandler;
            if (_mainWindow3DRendererLodChangedHandler is not null)
                renderer.LodChanged -= _mainWindow3DRendererLodChangedHandler;
            if (_mainWindow3DRendererLodSwitchFailedHandler is not null)
                renderer.LodSwitchFailed -= _mainWindow3DRendererLodSwitchFailedHandler;
            renderer.Dispose();
        }
        _mainWindow3DRendererFailedHandler = null;
        _mainWindow3DRendererLodChangedHandler = null;
        _mainWindow3DRendererLodSwitchFailedHandler = null;
        if (renderer is null)
        {
            foreach (var child in Character3DSurfaceHost.Children)
                if (child is Microsoft.Web.WebView2.Wpf.WebView2CompositionControl surface)
                    surface.Dispose();
        }
        Character3DSurfaceHost.Children.Clear();
    }

    private void MainWindow3DRenderer_RendererFailed(MainWindow3DRenderer source, string reason)
    {
        void FailIfCurrentRenderer()
        {
            if (ReferenceEquals(_mainWindow3DRenderer, source))
                FailMainWindow3D(reason);
        }

        if (Dispatcher.CheckAccess()) FailIfCurrentRenderer();
        else _ = Dispatcher.BeginInvoke((Action)FailIfCurrentRenderer);
    }

    private void MainWindow3DRenderer_LodChanged(MainWindow3DRenderer source, string lod)
    {
        void UpdateStatus()
        {
            if (ReferenceEquals(_mainWindow3DRenderer, source))
                StatusText.Text = "模型质量：" + lod.ToUpperInvariant();
        }

        if (Dispatcher.CheckAccess()) UpdateStatus();
        else _ = Dispatcher.BeginInvoke((Action)UpdateStatus);
    }

    private void MainWindow3DRenderer_LodSwitchFailed(MainWindow3DRenderer source, string lod, string reason)
    {
        void UpdateStatus()
        {
            if (ReferenceEquals(_mainWindow3DRenderer, source))
                StatusText.Text = "LOD 切换失败（" + lod.ToUpperInvariant() + "），已保留当前模型";
        }

        if (Dispatcher.CheckAccess()) UpdateStatus();
        else _ = Dispatcher.BeginInvoke((Action)UpdateStatus);
    }

    private bool IsBuiltInBichonActive() =>
        string.Equals(_settings.ActiveAvatarId, AvatarCatalogService.DefaultAvatarId, StringComparison.OrdinalIgnoreCase);

    private bool ActiveAvatarHasModel() =>
        IsBuiltInBichonActive() || _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId)?.Has3DModel == true;

    private bool HasActiveMainWindow3DModel() => _mainWindow3DEnabled && ActiveAvatarHasModel();

    private bool ShouldShowMainWindow3D() =>
        MainWindow3DFeatureGate.ShouldUse3DModel(HasActiveMainWindow3DModel(), _settings.Use3DModel);

    private void UpdateMainWindowDisplayMenu()
    {
        if (!ActiveAvatarHasModel())
            PetDisplayModeMenuItem.Header = "显示模式：图片（当前角色没有 3D 模型）";
        else if (!_mainWindow3DAssetsAvailable)
            PetDisplayModeMenuItem.Header = "显示模式：图片（未找到 3D 运行资源）";
        else if (!_mainWindow3DEnabled)
            PetDisplayModeMenuItem.Header = "显示模式：图片（3D 已关闭）";
        else if (_mainWindow3DFailed)
            PetDisplayModeMenuItem.Header = "3D 加载失败 · 重试 3D";
        else
            PetDisplayModeMenuItem.Header = _settings.Use3DModel == false ? "切换为 3D 模型" : "切换为备用图片";

        PetDisplayModeMenuItem.IsEnabled = HasActiveMainWindow3DModel();
        SetMainWindowLodMenuVisibility(HasActiveMainWindow3DModel() && IsBuiltInBichonActive());
    }

    private void SetMainWindowLodMenuVisibility(bool visible)
    {
        var contextMenu = Root.ContextMenu;
        if (contextMenu is null) return;
        foreach (var item in contextMenu.Items)
        {
            if (item is not System.Windows.Controls.MenuItem menuItem || menuItem.Tag is not string tag)
            {
                continue;
            }

            if (tag == "MainWindow3DRotationHint")
                menuItem.Visibility = HasActiveMainWindow3DModel() ? Visibility.Visible : Visibility.Collapsed;
            else if (tag == "MainWindowLod0" || tag == "MainWindowLod1")
                menuItem.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

            if (tag == "MainWindowLod0" || tag == "MainWindowLod1")
            {
                menuItem.IsEnabled = visible && _mainWindow3DReady && !_mainWindow3DFailed;
            }
        }
    }

    private void FailMainWindow3D(string reason)
    {
        if (_mainWindow3DFailed) return;
        ResetMainWindow3D();
        _mainWindow3DFailed = true;
        _mainWindow3DInitializationStarted = true;
        ApplyMainWindow3DPresentation();
        StatusText.Text = "3D 加载失败，已显示备用图片";
        AppLogger.Log("M6-3B renderer switched to image/vector fallback: " + reason);
    }

    private void ApplyMainWindow3DPresentation()
    {
        UpdateMainWindowDisplayMenu();

        var shouldShow3D = ShouldShowMainWindow3D();
        if (_mainWindow3DReady && shouldShow3D)
        {
            ThreeDLoadingOverlay.Visibility = Visibility.Collapsed;
            Character3DSurfaceHost.Opacity = 1;
            Character3DSurfaceHost.Visibility = Visibility.Visible;
            PetImage.Visibility = Visibility.Collapsed;
            FallbackPetCanvas.Visibility = Visibility.Collapsed;
            var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
            var petNickname = avatar is null ? null : ChatWelcomeMessageBuilder.GetPrimaryNickname(avatar);
            StatusText.Text = string.IsNullOrWhiteSpace(petNickname)
                ? "3D 角色已加载"
                : $"{petNickname}，你好呀";
            SetMainWindow3DActive(IsVisible && WindowState != WindowState.Minimized);
            return;
        }

        if (MainWindow3DFeatureGate.ShouldShowLoadingIndicator(
            shouldShow3D, _mainWindow3DReady, _mainWindow3DFailed))
        {
            Character3DSurfaceHost.Opacity = 0;
            Character3DSurfaceHost.Visibility = _mainWindow3DRenderer is null
                ? Visibility.Collapsed
                : Visibility.Visible;
            ThreeDLoadingOverlay.Visibility = Visibility.Visible;
            PetImage.Visibility = Visibility.Collapsed;
            FallbackPetCanvas.Visibility = Visibility.Collapsed;
            StatusText.Text = "3D 角色正在加载…";
            SetMainWindow3DActive(false);
            return;
        }

        ThreeDLoadingOverlay.Visibility = Visibility.Collapsed;
        if (_mainWindow3DRenderer is not null && !_mainWindow3DFailed)
        {
            Character3DSurfaceHost.Opacity = 0;
            Character3DSurfaceHost.Visibility = Visibility.Visible;
        }
        else
        {
            Character3DSurfaceHost.Opacity = 0;
            Character3DSurfaceHost.Visibility = Visibility.Collapsed;
        }

        PetImage.Visibility = _petImageLoaded ? Visibility.Visible : Visibility.Collapsed;
        FallbackPetCanvas.Visibility = _petImageLoaded ? Visibility.Collapsed : Visibility.Visible;
        SetMainWindow3DActive(false);
    }

    private void SetMainWindow3DActive(bool active)
    {
        var renderer = _mainWindow3DRenderer;
        if (renderer is null)
        {
            _mainWindow3DDiagnosticsTimer.Stop();
            return;
        }

        var shouldBeActive = active && ShouldShowMainWindow3D() && _mainWindow3DReady &&
            IsVisible && WindowState != WindowState.Minimized;
        _ = renderer.SetActiveAsync(shouldBeActive);

        if (shouldBeActive && _mainWindow3DReady && !_allowExit)
        {
            _mainWindow3DDiagnosticsTimer.Start();
        }
        else
        {
            _mainWindow3DDiagnosticsTimer.Stop();
        }
    }

    private async void MainWindow3DDiagnosticsTimer_Tick(object? sender, EventArgs e)
    {
        var renderer = _mainWindow3DRenderer;
        if (_mainWindow3DDiagnosticsInProgress || _allowExit || !_mainWindow3DReady ||
            renderer is null || !IsVisible || WindowState == WindowState.Minimized ||
            !ShouldShowMainWindow3D())
        {
            return;
        }

        _mainWindow3DDiagnosticsInProgress = true;
        try
        {
            var diagnostics = await renderer.GetDiagnosticsJsonAsync();
            if (!string.IsNullOrWhiteSpace(diagnostics))
            {
                AppLogger.LogPerformanceSnapshot("M6-4 periodic runtime/host performance snapshot: " + diagnostics);
            }
        }
        catch (Exception exception)
        {
            AppLogger.Log("M6-2C periodic runtime/host diagnostics failed.", exception);
        }
        finally
        {
            _mainWindow3DDiagnosticsInProgress = false;
        }
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        SetMainWindow3DActive(IsVisible && WindowState != WindowState.Minimized);
    }

    private void InitializeCompanionIdentities()
    {
        try
        {
            _companionIdentityStore.Initialize();
            foreach (var avatar in _avatarCatalogService.GetAvatars())
            {
                _companionIdentityStore.EnsureCompanion(avatar);
            }

            _activeCompanion = _companionIdentityStore.GetByAvatarId(_settings.ActiveAvatarId);
        }
        catch (Exception exception)
        {
            _activeCompanion = null;
            AppLogger.Log("Unable to initialize the local companion identity store. The desktop pet will continue without its interaction journal.", exception);
            return;
        }

        try
        {
            _chatHistoryStore.Initialize();
            _chatHistoryReady = true;
            try
            {
                var growth = new PersonalityGrowthStore(_chatHistoryStore.DatabasePath);
                growth.Initialize();
                _growthStore = growth;
            }
            catch (Exception) { /* Optional growth must not affect core behavior. */ }
        }
        catch (Exception exception)
        {
            _chatHistoryReady = false;
            AppLogger.Log("Unable to initialize local chat history. Chat history features will remain unavailable.", exception);
        }
    }

    private void SetActiveCompanion(AvatarProfile avatar)
    {
        try
        {
            _activeCompanion = _companionIdentityStore.EnsureCompanion(avatar);
        }
        catch (Exception exception)
        {
            _activeCompanion = null;
            AppLogger.Log("Unable to resolve the active companion identity.", exception);
        }
    }

    private void RecordInteraction(string eventType, string payloadJson = "{}")
    {
        if (_activeCompanion is null)
        {
            return;
        }

        try
        {
            _companionIdentityStore.RecordInteraction(
                _activeCompanion.Id,
                eventType,
                payloadJson);
        }
        catch (Exception exception)
        {
            AppLogger.Log($"Unable to record companion interaction '{eventType}'.", exception);
        }
    }

    private void LoadPetImage()
    {
        var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId)
            ?? _avatarCatalogService.GetAvatar(AvatarCatalogService.DefaultAvatarId);

        if (avatar is null)
        {
            _petImageLoaded = false;
            PetImage.Source = null;
            PetImage.Visibility = Visibility.Collapsed;
            FallbackPetCanvas.Visibility = Visibility.Visible;
            StatusText.Text = "默认角色不可用";
            return;
        }

        var imagePath = _avatarCatalogService.ResolveImagePath(avatar.Id);
        // A GLB-only role retains its own identity, even when using the bundled fallback picture.
        if (string.IsNullOrWhiteSpace(imagePath) && avatar.Has3DModel)
            imagePath = _avatarCatalogService.ResolveImagePath(AvatarCatalogService.DefaultAvatarId);
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            _petImageLoaded = false;
            PetImage.Source = null;
            PetImage.Visibility = Visibility.Collapsed;
            FallbackPetCanvas.Visibility = Visibility.Visible;
            StatusText.Text = $"{avatar.Name}图片未找到";
            AppLogger.Log($"Avatar image file is missing for '{avatar.Id}'.");
            return;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
            bitmap.DecodePixelWidth = 520;
            bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();

            PetImage.Source = bitmap;
            _petImageLoaded = true;
            PetImage.Visibility = Visibility.Visible;
            FallbackPetCanvas.Visibility = Visibility.Collapsed;
            var petNickname = ChatWelcomeMessageBuilder.GetPrimaryNickname(avatar);
            StatusText.Text = string.IsNullOrWhiteSpace(petNickname)
                ? "你好呀"
                : $"{petNickname}，你好呀";
        }
        catch (Exception exception)
        {
            AppLogger.Log($"Unable to load avatar image '{avatar.Id}'.", exception);
            _petImageLoaded = false;
            PetImage.Source = null;
            PetImage.Visibility = Visibility.Collapsed;
            FallbackPetCanvas.Visibility = Visibility.Visible;
            StatusText.Text = $"{avatar.Name}素材加载失败";
        }
    }

    private void ClickGestureTimer_Tick(object? sender, EventArgs e)
    {
        if (_clickGestureRecognizer.TryCompleteSingleClick(DateTimeOffset.UtcNow))
        {
            _clickGestureTimer.Stop();
            HandleSinglePetClick();
        }
    }

    private void HandleSinglePetClick()
    {
        ApplyBehavior(_behaviorEngine.OnPetClicked(DateTimeOffset.UtcNow));
        RecordInteraction("pet_clicked", "{\"clickCount\":1}");
    }

    private void FlushPendingPetClick()
    {
        _clickGestureTimer.Stop();
        if (_clickGestureRecognizer.FlushPendingSingleClick())
        {
            HandleSinglePetClick();
        }
    }

    private void BehaviorTimer_Tick(object? sender, EventArgs e)
    {
        var previousState = _behaviorEngine.CurrentState;
        var currentState = _behaviorEngine.Advance(DateTimeOffset.UtcNow);

        if (currentState != previousState)
        {
            ApplyBehavior(currentState);
        }

        if (!_settings.ActivityAwarenessEnabled)
        {
            _activityRhythmEngine.Reset();
        }
        else
        {
            var localNow = DateTimeOffset.Now;
            var elapsed = _activityClock.Elapsed;
            var activityNow = _activityClockOrigin + elapsed;
            if (_lastActivitySampleElapsed is null || elapsed - _lastActivitySampleElapsed.Value >= TimeSpan.FromSeconds(30))
            {
                _lastActivitySampleElapsed = elapsed;
                var idleDuration = _activityMonitor.GetIdleDuration();
                if (idleDuration is { } idle)
                {
                    var reminder = _activityRhythmEngine.Observe(activityNow, idle, acknowledge: false);
                    if (reminder?.Type == CareReminderType.TakeBreak && TryDeliverCare(reminder.Type, localNow, out var context))
                    {
                        _activityRhythmEngine.MarkDelivered(activityNow);
                        var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
                        ShowCareReminder(CareReminderMessageBuilder.BuildBreakReminder(avatar, ReadActiveGrowth(), context.Concise), "桌面伙伴 · 休息提醒");
                    }
                }
                else
                {
                    _activityRhythmEngine.Reset();
                }
            }
        }

        if (_settings.WeatherRemindersEnabled &&
            !_weatherRefreshInProgress &&
            (_lastWeatherRefreshElapsed is null || _activityClock.Elapsed - _lastWeatherRefreshElapsed.Value >= TimeSpan.FromHours(1)))
        {
            _ = RefreshWeatherAsync(forceLocationRefresh: false);
        }
    }

    private bool TryDeliverCare(CareReminderType type, DateTimeOffset now, out CareContext context, bool mark = true)
    {
        var idle = _settings.ActivityAwarenessEnabled ? _activityMonitor.GetIdleDuration() : null;
        bool? active = idle is { } duration ? duration < ActivityRhythmEngine.ActiveIdleThreshold : null;
        bool quiet = _settings.CarePausedUntilUtc is { } until && until > now, busy = _audioService.IsVoicePlaybackActive, reduce = false, reduceBreaks = false, concise = false, increase = false;
        try
        {
            if (_careMemoryReady && _activeCompanion is { } companion &&
                _careMemoryStore.IsAutomaticEnabled(companion.Id) && _careMemoryStore.IsRetrievalEnabled(companion.Id))
            {
                foreach (var memory in _careMemoryStore.ReadCarePreferences(companion.Id))
                {
                    // Immediate quiet commands are device controls, not memory-derived.
                    busy |= memory.Topic == "状态·忙碌自述" && (memory.Content.Contains("很忙") || memory.Content.Contains("有点忙"));
                    increase |= memory.Topic == "关怀·提醒频率" && memory.Content == "用户希望适当增加主动提醒";
                    reduce |= memory.Topic == "关怀·提醒频率" && memory.Content == "用户希望减少主动提醒";
                    reduceBreaks |= memory.Topic == "关怀·休息提醒" && memory.Content == "用户希望减少休息提醒";
                    concise |= memory.Topic == "关怀·提醒方式" && memory.Content == "用户希望提醒简短";
                }
            }
        }
        catch (Exception exception)
        {
            AppLogger.Log("Care context retrieval failed.", exception);
            quiet = true;
        }
        context = new CareContext(now, _chatWindow is { IsVisible: true }, active, quiet, busy, reduce, reduceBreaks, concise, increase);
        if (_allowExit || !_carePolicy.CanDeliver(type, context)) return false;
        if (mark) RecordCareDelivery(now);
        return true;
    }

    private string ApplyCareControl(CareControlAction action)
    {
        _settings.CarePausedUntilUtc = CareControlCommand.Apply(action, DateTimeOffset.UtcNow);
        var saved = SaveSettings();
        var reply = action == CareControlAction.Pause
            ? "已暂停主动提醒两小时，你也可以随时说“恢复主动提醒”。"
            : "已恢复普通主动提醒，仍会遵守提醒频率及其他关怀设置。";
        return saved ? reply : reply + "（本次设置未能保存，重启后可能失效。）";
    }

    private void RecordCareDelivery(DateTimeOffset now)
    {
        _carePolicy.MarkDelivered(now);
        _settings.CareDeliveryHistoryUtc = _carePolicy.Snapshot();
        SaveSettings();
    }

    private PersonalityGrowthProfile? ReadActiveGrowth()
    {
        try { return _activeCompanion is { } companion ? _growthStore?.Read(companion.Id) : null; }
        catch (Exception) { return null; }
    }

    private void ShowCareReminder(string message, string title = "桌面伙伴 · 关怀提醒")
    {
        StatusText.Text = message;
        if (!IsActive)
        {
            (System.Windows.Application.Current as App)?.ShowTrayNotification(title, message);
        }
    }

    private async Task RefreshWeatherAsync(bool forceLocationRefresh)
    {
        if (!_settings.WeatherRemindersEnabled || _allowExit)
        {
            return;
        }

        if (_weatherRefreshInProgress)
        {
            return;
        }

        if (_weatherService is null)
        {
            _lastWeatherRefreshElapsed = _activityClock.Elapsed;
            StatusText.Text = "国内天气服务未配置；本地关怀仍可使用。";
            return;
        }

        _weatherRefreshInProgress = true;
        var refreshCancellation = new CancellationTokenSource();
        _weatherRefreshCancellation = refreshCancellation;
        var cancellationToken = refreshCancellation.Token;

        try
        {
            var location = await ResolveCareLocationAsync(forceLocationRefresh, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!_settings.WeatherRemindersEnabled || location is null)
            {
                if (_settings.WeatherRemindersEnabled &&
                    string.IsNullOrWhiteSpace(_settings.PreferredLocation) &&
                    !_settings.AutomaticIpLocationEnabled)
                {
                    StatusText.Text = "天气提醒已开启；请手动设置关注城市。";
                }

                _lastWeatherRefreshElapsed = _activityClock.Elapsed;
                return;
            }

            var snapshot = await _weatherService.GetForecastAsync(location, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!_settings.WeatherRemindersEnabled)
            {
                return;
            }

            var now = DateTimeOffset.UtcNow;
            _lastWeatherRefreshElapsed = _activityClock.Elapsed;
            var alert = _weatherReminderPolicy.Evaluate(snapshot, now);
            if (alert is null || !TryDeliverCare(alert.Type, now, out var context, mark: false) || !TryMarkWeatherReminder(alert.Type, now))
            {
                return;
            }

            var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
            RecordCareDelivery(now);
            ShowCareReminder(
                CareReminderMessageBuilder.BuildWeatherReminder(avatar, location, alert, ReadActiveGrowth(), context.Concise, snapshot.Attribution),
                "桌面伙伴 · 天气提醒");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Disabling weather care or changing its location cancels the in-flight request.
        }
        catch (OperationCanceledException)
        {
            _lastWeatherRefreshElapsed = _activityClock.Elapsed;
            AppLogger.Log("Weather and location refresh timed out.");
        }
        catch (Exception)
        {
            _lastWeatherRefreshElapsed = _activityClock.Elapsed;
            AppLogger.Log("Weather and location refresh failed; no weather reminder was issued.");
        }
        finally
        {
            if (ReferenceEquals(_weatherRefreshCancellation, refreshCancellation))
            {
                _weatherRefreshCancellation = null;
            }

            refreshCancellation.Dispose();
            _weatherRefreshInProgress = false;

            if (_weatherRefreshPending && _settings.WeatherRemindersEnabled && !_allowExit)
            {
                _weatherRefreshPending = false;
                _ = RefreshWeatherAsync(forceLocationRefresh: true);
            }
            else
            {
                _weatherRefreshPending = false;
            }
        }
    }

    private bool TryMarkWeatherReminder(CareReminderType type, DateTimeOffset now)
    {
        var lastReminderAt = type switch
        {
            CareReminderType.ColdWeather => _settings.LastColdWeatherReminderAtUtc,
            CareReminderType.RainExpected => _settings.LastRainReminderAtUtc,
            CareReminderType.HeatWarning => _settings.LastHeatReminderAtUtc,
            _ => null
        };

        if (lastReminderAt is not null &&
            now >= lastReminderAt.Value &&
            now - lastReminderAt.Value < TimeSpan.FromHours(6))
        {
            return false;
        }

        switch (type)
        {
            case CareReminderType.ColdWeather:
                _settings.LastColdWeatherReminderAtUtc = now;
                break;
            case CareReminderType.RainExpected:
                _settings.LastRainReminderAtUtc = now;
                break;
            case CareReminderType.HeatWarning:
                _settings.LastHeatReminderAtUtc = now;
                break;
            default:
                return false;
        }

        SaveSettings();
        return true;
    }

    private async Task<CareLocation?> ResolveCareLocationAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        if (_weatherService is null) return null;
        var now = DateTimeOffset.UtcNow;
        var manualQuery = _settings.PreferredLocation?.Trim() ?? string.Empty;
        if (manualQuery.Length > 0)
        {
            var cachedManual = GetCachedLocation("qweather-manual");
            if (!forceRefresh &&
                cachedManual is not null &&
                string.Equals(_settings.CachedLocationQuery, manualQuery, StringComparison.OrdinalIgnoreCase) &&
                _settings.CachedLocationUpdatedAtUtc is { } manualUpdatedAt &&
                now >= manualUpdatedAt &&
                now - manualUpdatedAt < TimeSpan.FromDays(30))
            {
                return cachedManual;
            }

            var resolvedManual = await _weatherService.ResolveCityAsync(manualQuery, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (resolvedManual is null)
            {
                StatusText.Text = "没有找到这个城市；请补充省份或国家/地区名称。";
                return null;
            }

            resolvedManual = resolvedManual with { Source = "qweather-manual" };
            SaveCachedLocation(resolvedManual, manualQuery);
            return resolvedManual;
        }

        if (!_settings.AutomaticIpLocationEnabled)
        {
            return null;
        }

        // Revalidate the current exit before each weather refresh. A previously trusted
        // city is not evidence of the current location after a network change.
        var localRouteWarning = _networkPrivacyInspector.GetPotentialAnonymizationReason();
        if (localRouteWarning is not null)
        {
            StatusText.Text = $"{localRouteWarning}；暂不使用自动位置进行天气提醒。";
            return null;
        }

        var ipResult = await _ipLocationService.ResolveCurrentAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ipResult.IsTrusted || string.IsNullOrWhiteSpace(ipResult.City) ||
            string.IsNullOrWhiteSpace(ipResult.Country))
        {
            StatusText.Text = $"{ipResult.RejectionReason ?? "无法确认网络位置"}；未采用出口城市，可在设置中手动指定关注城市。";
            return null;
        }

        // A trusted provider supplies a coarse city/country. Resolve coordinates separately;
        // never infer coordinates from a VPN exit or persist the raw public IP.
        var geocodedIpCity = await _weatherService.ResolveCityAsync($"{ipResult.City}, {ipResult.Country}", cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (geocodedIpCity is null)
        {
            StatusText.Text = "已确认网络出口可信，但无法将其城市解析为天气坐标；请手动指定关注城市。";
            return null;
        }

        if (!IsIpLocationTimeZoneConsistent(geocodedIpCity))
        {
            StatusText.Text = "自动 IP 城市的时区与 Windows 本机时区差异较大，可能存在 VPN/代理；未采用出口城市。";
            return null;
        }

        var trustedLocation = geocodedIpCity with { Source = "ip" };
        SaveCachedLocation(trustedLocation, query: null);
        return trustedLocation;
    }

    private static bool IsIpLocationTimeZoneConsistent(CareLocation location)
    {
        if (string.IsNullOrWhiteSpace(location.TimeZoneId) ||
            string.Equals(location.TimeZoneId, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var cityTimeZone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZoneId);
            var now = DateTimeOffset.UtcNow;
            var systemOffset = TimeZoneInfo.Local.GetUtcOffset(now);
            var cityOffset = cityTimeZone.GetUtcOffset(now);
            return LocationTrustPolicy.IsTimeZoneConsistent(systemOffset, cityOffset);
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    private CareLocation? GetCachedLocation(string? requiredSource = null)
    {
        if (_settings.CachedLocationLatitude is not { } latitude ||
            _settings.CachedLocationLongitude is not { } longitude ||
            string.IsNullOrWhiteSpace(_settings.CachedLocationCity) ||
            string.IsNullOrWhiteSpace(_settings.CachedLocationCountry))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(requiredSource) &&
            !string.Equals(_settings.CachedLocationSource, requiredSource, StringComparison.Ordinal))
        {
            return null;
        }

        return new CareLocation(
            _settings.CachedLocationName ?? $"{_settings.CachedLocationCity}, {_settings.CachedLocationCountry}",
            _settings.CachedLocationCity,
            _settings.CachedLocationCountry,
            latitude,
            longitude,
            _settings.CachedLocationTimeZoneId ?? "auto",
            _settings.CachedLocationSource ?? "cached",
            _settings.CachedLocationUpdatedAtUtc ?? DateTimeOffset.MinValue);
    }

    private void SaveCachedLocation(CareLocation location, string? query)
    {
        _settings.CachedLocationName = location.DisplayName;
        _settings.CachedLocationCity = location.City;
        _settings.CachedLocationCountry = location.Country;
        _settings.CachedLocationLatitude = location.Latitude;
        _settings.CachedLocationLongitude = location.Longitude;
        _settings.CachedLocationTimeZoneId = location.TimeZoneId;
        _settings.CachedLocationSource = location.Source;
        _settings.CachedLocationQuery = query;
        _settings.CachedLocationUpdatedAtUtc = DateTimeOffset.UtcNow;
        SaveSettings();
    }

    private void ApplyBehavior(PetBehaviorState state)
    {
        var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
        var presentation = _behaviorPresentationResolver.Resolve(state, avatar);

        if (_petImageLoaded)
        {
            StatusText.Text = presentation.Message;
        }

        _behaviorAnimation.Apply(presentation.VisualEffect);

        var renderer = _mainWindow3DRenderer;
        if (_mainWindow3DReady && renderer is not null)
        {
            _ = renderer.SetBehaviorStateAsync(state, avatar?.RigProfile);
        }
    }

    private static double Clamp(double value, double min, double max) =>
        Math.Max(min, Math.Min(value, max));

    private static void StartLightPulse(UIElement light, int delayMilliseconds)
    {
        var animation = new DoubleAnimation
        {
            From = 0.25,
            To = 1,
            Duration = TimeSpan.FromSeconds(0.9),
            AutoReverse = true,
            BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
            RepeatBehavior = RepeatBehavior.Forever
        };

        light.BeginAnimation(UIElement.OpacityProperty, animation);
    }

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (TryBeginMainWindow3DRotation(e)) return;

        _wasDragged = false;
        _mouseDownPosition = e.GetPosition(this);
        _dragCandidate = true;
    }

    private bool TryBeginMainWindow3DRotation(MouseButtonEventArgs e)
    {
        if (!_mainWindow3DReady ||
            _mainWindow3DRenderer is null ||
            !Character3DSurfaceHost.IsVisible || !ShouldShowMainWindow3D() ||
            (Keyboard.Modifiers & ModifierKeys.Shift) != ModifierKeys.Shift)
        {
            return false;
        }

        var position = e.GetPosition(Character3DSurfaceHost);
        if (position.X < 0 || position.Y < 0 ||
            position.X > Character3DSurfaceHost.ActualWidth ||
            position.Y > Character3DSurfaceHost.ActualHeight)
        {
            return false;
        }

        _mainWindow3DRotationGesture = true;
        _dragCandidate = false;
        _lastRotationPointerX = e.GetPosition(this).X;
        if (!Mouse.Capture(this, CaptureMode.SubTree))
        {
            _mainWindow3DRotationGesture = false;
            return false;
        }

        StatusText.Text = "拖动旋转小狗";
        e.Handled = true;
        return true;
    }

    private void Window_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_mainWindow3DRotationGesture)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndMainWindow3DRotationGesture();
                return;
            }

            var currentX = e.GetPosition(this).X;
            var rotationDeltaX = currentX - _lastRotationPointerX;
            _lastRotationPointerX = currentX;
            if (Math.Abs(rotationDeltaX) >= 0.25)
            {
                _mainWindow3DCameraAlpha = MainWindow3DRotationMath.ApplyHorizontalDrag(
                    _mainWindow3DCameraAlpha,
                    rotationDeltaX);
                var renderer = _mainWindow3DRenderer;
                if (renderer is not null && _mainWindow3DReady)
                {
                    _ = renderer.SetCameraAlphaAsync(_mainWindow3DCameraAlpha);
                }
            }

            e.Handled = true;
            return;
        }

        if (!_dragCandidate || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = e.GetPosition(this);
        var deltaX = Math.Abs(current.X - _mouseDownPosition.X);
        var deltaY = Math.Abs(current.Y - _mouseDownPosition.Y);

        if (deltaX < SystemParameters.MinimumHorizontalDragDistance &&
            deltaY < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragCandidate = false;
        _wasDragged = true;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse can be released before DragMove starts; this is harmless.
        }
    }

    private void EndMainWindow3DRotationGesture()
    {
        _mainWindow3DRotationGesture = false;
        if (Mouse.Captured == this) Mouse.Capture(null);
    }

    private void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_mainWindow3DRotationGesture)
        {
            EndMainWindow3DRotationGesture();
            _dragCandidate = false;
            StatusText.Text = "模型朝向已调整";
            e.Handled = true;
            return;
        }

        _dragCandidate = false;
    }

    private void PetCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_wasDragged)
        {
            _wasDragged = false;
            return;
        }

        var position = e.GetPosition(PetCanvas);
        var result = _clickGestureRecognizer.RegisterClick(
            DateTimeOffset.UtcNow,
            position.X,
            position.Y);

        if (result.CompletedSingleClicks > 0)
        {
            HandleSinglePetClick();
        }

        if (result.IsDoubleClick)
        {
            _clickGestureTimer.Stop();
            RecordInteraction("pet_double_clicked", "{\"action\":\"open_gift\"}");
            OpenGift("pet_double_click");
            return;
        }

        if (result.HasPendingSingleClick)
        {
            _clickGestureTimer.Stop();
            _clickGestureTimer.Start();
        }
    }

    private void GiftButton_Click(object sender, RoutedEventArgs e) =>
        OpenGift("context_menu");

    private void OpenGift(string source)
    {
        ApplyBehavior(_behaviorEngine.OnGiftOpened(DateTimeOffset.UtcNow));
        RecordInteraction("gift_opened", $"{{\"source\":\"{source}\"}}");
    }

    public void ShowFromTray()
    {
        var wasHidden = !IsVisible;
        if (wasHidden)
        {
            Show();
            ApplyBehavior(_behaviorEngine.OnWake(DateTimeOffset.UtcNow));
            RecordInteraction("woke_from_tray");
        }

        WindowState = WindowState.Normal;
        Activate();
        SetMainWindow3DActive(true);
    }

    public void HideToTray()
    {
        if (!IsVisible)
        {
            return;
        }

        FlushPendingPetClick();
        SetMainWindow3DActive(false);
        _settingsWindow?.Close();
        _avatarManagerWindow?.Close();
        _chatWindow?.Close();
        _threeDPreviewWindow?.Close();
        SaveSettings();
        RecordInteraction("hidden_to_tray", "{\"source\":\"user_action\"}");
        Hide();
    }

    public void OpenSettingsWindow()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        if (!IsVisible)
        {
            ShowFromTray();
        }

        var settingsWindow = new SettingsWindow(
            CopySettings(_settings),
            _audioService.IsAvailable,
            ApplySettings,
            ResetWindowPosition)
        {
            Owner = this
        };

        _settingsWindow = settingsWindow;
        settingsWindow.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, settingsWindow))
            {
                _settingsWindow = null;
            }
        };

        settingsWindow.Show();
        settingsWindow.Activate();
    }

    public void OpenAvatarManagerWindow()
    {
        if (_avatarManagerWindow is { IsVisible: true })
        {
            _avatarManagerWindow.Activate();
            return;
        }

        if (!IsVisible)
        {
            ShowFromTray();
        }

        var manager = new AvatarManagerWindow(
            _avatarCatalogService,
            SetActiveAvatar,
            DeleteAvatar,
            () => _settings.ActiveAvatarId,
            ApplyAvatarModelTransformAsync,
            RefreshActiveAvatarModelAsync)
        {
            Owner = this
        };

        _avatarManagerWindow = manager;
        manager.Closed += (_, _) =>
        {
            if (ReferenceEquals(_avatarManagerWindow, manager))
            {
                _avatarManagerWindow = null;
            }
        };

        manager.Show();
        manager.Activate();
    }

    public void OpenChatWindow()
    {
        if (_chatWindow is { IsVisible: true })
        {
            _chatWindow.Activate();
            return;
        }

        if (!IsVisible)
        {
            ShowFromTray();
        }

        var avatar = _avatarCatalogService.GetAvatar(_settings.ActiveAvatarId);
        if (avatar is null)
        {
            System.Windows.MessageBox.Show("当前角色不可用，暂时无法打开聊天窗口。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var app = System.Windows.Application.Current as App;
        var provider = app?.AiChatProvider;
        if (provider is null)
        {
            System.Windows.MessageBox.Show("AI 服务初始化失败。桌宠仍可离线使用，请检查本地日志。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _activeCompanion ??= _companionIdentityStore.EnsureCompanion(avatar);
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to load the companion identity for chat.", exception);
            System.Windows.MessageBox.Show("伙伴身份数据暂时不可用，请检查本地日志。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!_chatHistoryReady)
        {
            System.Windows.MessageBox.Show("本地聊天记录数据库初始化失败，暂时无法打开聊天窗口。桌宠其他功能不受影响。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var companion = _activeCompanion;
        if (companion is null)
        {
            System.Windows.MessageBox.Show("伙伴身份数据暂时不可用，请稍后重试。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ChatWindow chat;
        try
        {
            chat = new ChatWindow(provider, companion, avatar, () => _behaviorEngine.CurrentState, _chatHistoryStore, ApplyCareControl, _audioService.SetVoicePlaybackActive)
            {
                Owner = this
            };
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to open the chat window or load local chat history.", exception);
            System.Windows.MessageBox.Show("聊天窗口打开失败，请检查本地聊天数据库和应用日志。", "桌面伙伴", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _chatWindow = chat;
        chat.Closed += (_, _) =>
        {
            if (ReferenceEquals(_chatWindow, chat))
            {
                _chatWindow = null;
            }
        };
        chat.Show();
        chat.Activate();
    }

    private (bool Success, bool Saved) SetActiveAvatar(string avatarId)
    {
        var avatar = _avatarCatalogService.GetAvatar(avatarId);
        if (avatar is null ||
            (!avatar.IsBuiltIn && _avatarCatalogService.ResolveImagePath(avatarId) is null &&
             _avatarCatalogService.ResolveModelPath(avatarId) is null))
        {
            return (false, false);
        }

        FlushPendingPetClick();
        _chatWindow?.Close();
        if (!string.Equals(_settings.ActiveAvatarId, avatar.Id, StringComparison.OrdinalIgnoreCase))
        {
            ResetMainWindow3D();
            if (avatar.Has3DModel) _settings.Use3DModel = true;
        }
        _settings.ActiveAvatarId = avatar.Id;
        SetActiveCompanion(avatar);
        LoadPetImage();
        ApplyMainWindow3DPresentation();
        _ = TryInitializeMainWindow3DAsync();
        ApplyBehavior(_behaviorEngine.CurrentState);
        var saved = SaveSettings();
        return (true, saved);
    }

    private (bool Success, bool Saved) DeleteAvatar(string avatarId)
    {
        FlushPendingPetClick();
        var wasActive = string.Equals(
            _settings.ActiveAvatarId,
            avatarId,
            StringComparison.OrdinalIgnoreCase);

        if (wasActive)
        {
            _chatWindow?.Close();
            ResetMainWindow3D();
        }

        if (!_avatarCatalogService.Delete(avatarId))
        {
            if (wasActive) { ApplyMainWindow3DPresentation(); _ = TryInitializeMainWindow3DAsync(); }
            return (false, false);
        }

        try
        {
            _companionIdentityStore.ArchiveByAvatarId(avatarId);
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to archive the removed companion identity; its local record was retained.", exception);
        }

        if (!wasActive)
        {
            return (true, true);
        }

        _settings.ActiveAvatarId = AvatarCatalogService.DefaultAvatarId;
        var defaultAvatar = _avatarCatalogService.GetAvatar(AvatarCatalogService.DefaultAvatarId);
        if (defaultAvatar is not null)
        {
            SetActiveCompanion(defaultAvatar);
        }

        LoadPetImage();
        ApplyMainWindow3DPresentation();
        _ = TryInitializeMainWindow3DAsync();
        ApplyBehavior(_behaviorEngine.CurrentState);
        return (true, SaveSettings());
    }

    private (PetSettings Settings, bool Saved) ApplySettings(PetSettings requested)
    {
        var musicChanged = requested.MusicEnabled != _settings.MusicEnabled;
        var weatherSettingsChanged =
            requested.AutomaticIpLocationEnabled != _settings.AutomaticIpLocationEnabled ||
            requested.WeatherRemindersEnabled != _settings.WeatherRemindersEnabled ||
            !string.Equals(requested.PreferredLocation, _settings.PreferredLocation, StringComparison.Ordinal);

        _settings.AlwaysOnTop = requested.AlwaysOnTop;
        _settings.SnowEnabled = requested.SnowEnabled;
        _settings.DecorativeLightsEnabled = requested.DecorativeLightsEnabled;
        _settings.MusicEnabled = requested.MusicEnabled;
        _settings.ActivityAwarenessEnabled = requested.ActivityAwarenessEnabled;
        _settings.AutomaticIpLocationEnabled = requested.AutomaticIpLocationEnabled;
        _settings.WeatherRemindersEnabled = requested.WeatherRemindersEnabled;
        _settings.PreferredLocation = requested.PreferredLocation?.Trim() ?? string.Empty;

        Topmost = _settings.AlwaysOnTop;
        _snowAnimation.SetEnabled(_settings.SnowEnabled);
        SetLightsEnabled(_settings.DecorativeLightsEnabled);

        if (musicChanged)
        {
            try
            {
                if (_settings.MusicEnabled)
                {
                    if (!_audioService.SetEnabled(true))
                    {
                        _settings.MusicEnabled = false;
                        StatusText.Text = "音乐素材尚未加入";
                    }
                }
                else
                {
                    _audioService.SetEnabled(false);
                }
            }
            catch (Exception exception)
            {
                _settings.MusicEnabled = false;
                AppLogger.Log("Unable to apply the background music setting.", exception);
                StatusText.Text = "音乐启动失败，请检查本地日志";
            }
        }

        var saved = SaveSettings();
        if (weatherSettingsChanged)
        {
            _lastWeatherRefreshElapsed = null;
            _weatherRefreshCancellation?.Cancel();

            if (_settings.WeatherRemindersEnabled)
            {
                if (_weatherRefreshInProgress)
                {
                    _weatherRefreshPending = true;
                }
                else
                {
                    _ = RefreshWeatherAsync(forceLocationRefresh: true);
                }
            }
            else
            {
                _weatherRefreshPending = false;
            }
        }

        return (CopySettings(_settings), saved);
    }

    private bool ResetWindowPosition()
    {
        var workArea = SystemParameters.WorkArea;
        Left = Clamp(workArea.Right - Width - 24, workArea.Left, workArea.Right - Width);
        Top = Clamp(workArea.Bottom - Height - 24, workArea.Top, workArea.Bottom - Height);
        return SaveSettings();
    }

    private static PetSettings CopySettings(PetSettings source) => new()
    {
        WindowLeft = source.WindowLeft,
        WindowTop = source.WindowTop,
        ActiveAvatarId = source.ActiveAvatarId,
        Use3DModel = source.Use3DModel,
        AlwaysOnTop = source.AlwaysOnTop,
        SnowEnabled = source.SnowEnabled,
        DecorativeLightsEnabled = source.DecorativeLightsEnabled,
        MusicEnabled = source.MusicEnabled,
        WindowWidth = source.WindowWidth,
        WindowHeight = source.WindowHeight,
        ActivityAwarenessEnabled = source.ActivityAwarenessEnabled,
        AutomaticIpLocationEnabled = source.AutomaticIpLocationEnabled,
        WeatherRemindersEnabled = source.WeatherRemindersEnabled,
        PreferredLocation = source.PreferredLocation,
        CachedLocationName = source.CachedLocationName,
        CachedLocationCity = source.CachedLocationCity,
        CachedLocationCountry = source.CachedLocationCountry,
        CachedLocationLatitude = source.CachedLocationLatitude,
        CachedLocationLongitude = source.CachedLocationLongitude,
        CachedLocationTimeZoneId = source.CachedLocationTimeZoneId,
        CachedLocationSource = source.CachedLocationSource,
        CachedLocationQuery = source.CachedLocationQuery,
        CachedLocationUpdatedAtUtc = source.CachedLocationUpdatedAtUtc,
        LastColdWeatherReminderAtUtc = source.LastColdWeatherReminderAtUtc,
        LastRainReminderAtUtc = source.LastRainReminderAtUtc,
        CarePausedUntilUtc = source.CarePausedUntilUtc,
        CareDeliveryHistoryUtc = source.CareDeliveryHistoryUtc,
        LastHeatReminderAtUtc = source.LastHeatReminderAtUtc
    };

    public void ToggleSnow()
    {
        _settings.SnowEnabled = !_settings.SnowEnabled;
        _snowAnimation.SetEnabled(_settings.SnowEnabled);
        StatusText.Text = _settings.SnowEnabled ? "雪花飘起来啦" : "雪花暂时休息";
        SaveSettings();
    }

    public void ToggleLights()
    {
        _settings.DecorativeLightsEnabled = !_settings.DecorativeLightsEnabled;
        SetLightsEnabled(_settings.DecorativeLightsEnabled);
        StatusText.Text = _settings.DecorativeLightsEnabled ? "小灯亮起来啦" : "装饰灯已关闭";
        SaveSettings();
    }

    public void ToggleMusic()
    {
        var proposed = CopySettings(_settings);
        proposed.MusicEnabled = !_settings.MusicEnabled;
        var result = ApplySettings(proposed);

        StatusText.Text = !result.Saved
            ? "设置已应用，但保存失败，请检查本地日志"
            : result.Settings.MusicEnabled
                ? "音乐播放中"
                : proposed.MusicEnabled
                    ? "音乐素材不可用或启动失败"
                    : "音乐已关闭";
    }

    private void SetLightsEnabled(bool enabled)
    {
        var lights = new[] { LightOne, LightTwo, LightThree, LightFour };
        for (var index = 0; index < lights.Length; index++)
        {
            if (enabled)
            {
                StartLightPulse(lights[index], index * 250);
            }
            else
            {
                lights[index].BeginAnimation(UIElement.OpacityProperty, null);
                lights[index].Opacity = 0.12;
            }
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettingsWindow();
    private void Chat_Click(object sender, RoutedEventArgs e) => OpenChatWindow();

    private void ThreeDPreview_Click(object sender, RoutedEventArgs e)
    {
        if (_threeDPreviewWindow is { IsVisible: true })
        {
            _threeDPreviewWindow.Activate();
            return;
        }

        ThreeDPreviewWindow? previewWindow = null;
        try
        {
            previewWindow = new ThreeDPreviewWindow();
            _threeDPreviewWindow = previewWindow;
            previewWindow.Closed += (_, _) => _threeDPreviewWindow = null;
            previewWindow.Show();
            previewWindow.Activate();
        }
        catch (Exception exception)
        {
            _threeDPreviewWindow = null;
            try { previewWindow?.Close(); }
            catch (Exception closeException) { AppLogger.Log("Unable to close a partially opened M6 preview window.", closeException); }

            AppLogger.Log("Unable to open the M6 3D preview window.", exception);
            System.Windows.MessageBox.Show(
                "3D 预览窗口无法启动。桌宠仍会继续运行；请检查本地日志获取异常详情。",
                "M6 3D 技术预览",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
    private void TogglePetDisplayMode_Click(object sender, RoutedEventArgs e)
    {
        if (!HasActiveMainWindow3DModel()) return;

        if (_mainWindow3DFailed)
        {
            ResetMainWindow3D();
            _settings.Use3DModel = true;
        }
        else
        {
            _settings.Use3DModel = _settings.Use3DModel == false;
        }
        ApplyMainWindow3DPresentation();
        _ = TryInitializeMainWindow3DAsync();
        var saved = SaveSettings();

        StatusText.Text = _settings.Use3DModel == true
            ? (_mainWindow3DReady ? "已切换为 3D 模型" : "正在准备 3D 模型")
            : "已切换为备用图片";
        if (!saved) StatusText.Text += "（设置未保存）";
    }

    private async void MainWindowLod0_Click(object sender, RoutedEventArgs e) => await RequestMainWindow3DLodAsync("lod0");
    private async void MainWindowLod1_Click(object sender, RoutedEventArgs e) => await RequestMainWindow3DLodAsync("lod1");

    private async Task RequestMainWindow3DLodAsync(string lod)
    {
        var renderer = _mainWindow3DRenderer;
        if (!_mainWindow3DReady || renderer is null || !IsBuiltInBichonActive())
        {
            StatusText.Text = "当前角色没有可切换的 LOD";
            return;
        }

        StatusText.Text = "正在切换模型质量：" + lod.ToUpperInvariant();
        if (!await renderer.SetLodAsync(lod))
        {
            StatusText.Text = "LOD 切换请求失败";
            return;
        }

        var diagnostics = await renderer.GetDiagnosticsJsonAsync();
        if (!string.IsNullOrWhiteSpace(diagnostics))
        {
            AppLogger.LogPerformanceSnapshot("M6-4 runtime diagnostics: " + diagnostics);
        }
    }

    private void Avatars_Click(object sender, RoutedEventArgs e) => OpenAvatarManagerWindow();
    private void ToggleSnow_Click(object sender, RoutedEventArgs e) => ToggleSnow();
    private void ToggleLights_Click(object sender, RoutedEventArgs e) => ToggleLights();
    private void ToggleMusic_Click(object sender, RoutedEventArgs e) => ToggleMusic();
    private void Hide_Click(object sender, RoutedEventArgs e) => HideToTray();
    private void Exit_Click(object sender, RoutedEventArgs e) => ExitApplication();

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowExit)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        SaveSettings();
    }

    public void ExitApplication()
    {
        if (_allowExit)
        {
            return;
        }

        FlushPendingPetClick();
        _allowExit = true;
        RecordInteraction("application_exited", "{\"source\":\"explicit_exit\"}");
        _settingsWindow?.Close();
        _avatarManagerWindow?.Close();
        _chatWindow?.Close();
        _threeDPreviewWindow?.Close();
        SaveSettings();
        _behaviorTimer.Stop();
        _behaviorTimer.Tick -= BehaviorTimer_Tick;
        _mainWindow3DDiagnosticsTimer.Stop();
        _mainWindow3DDiagnosticsTimer.Tick -= MainWindow3DDiagnosticsTimer_Tick;
        _clickGestureTimer.Stop();
        _clickGestureTimer.Tick -= ClickGestureTimer_Tick;
        _activityRhythmEngine.Reset();
        _weatherRefreshPending = false;
        _weatherRefreshCancellation?.Cancel();
        ResetMainWindow3D();
        _behaviorAnimation.Dispose();
        _snowAnimation.Dispose();
        _audioService.Dispose();
        _careHttpClient.Dispose();
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private bool SaveSettings()
    {
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _settings.AlwaysOnTop = Topmost;
        return _settingsService.Save(_settings);
    }
}
