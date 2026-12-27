using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using PKUDesktop.Models;
using PKUDesktop.Services;

namespace PKUDesktop.Controls;

/// <summary>
/// High-performance WebView2 tab host:
/// - Maps localized PKU-Art SVG icons onto a zero-latency WebView2 virtual host (https://pku-art-icons.local/).
/// - Registers lightweight bootstrap + native two-stage PkuArtEngine ONCE at WebView2 creation (before
///   ReadyTask completes and before first navigation), eliminating cross-origin/popup races and achieving
///   0-frame FOUC on course/elective/iaaa/onlineroomse (main frames and child iframes).
/// - Uses native Chromium C++ CDP Emulation.setAutoDarkModeOverride for 60fps dark mode on non-PKU-Art sites.
/// - Handles NewWindowRequested via official Deferral + args.NewWindow so POST/SSO/window.open popups never stall.
/// </summary>
public sealed class WebPageHost : Grid, IDisposable
{
    private readonly CoreWebView2Environment _environment;
    private readonly Func<AppConfig> _configGetter;
    private readonly CredentialStore _credStore;
    private readonly Func<string, Task<CoreWebView2?>> _openPopupWindowAsync;
    private readonly AutofillGuard _iaaaGuard = new(12.0);
    private readonly AutofillGuard _portalLoginGuard = new(20.0);
    private readonly TaskCompletionSource<CoreWebView2?> _readyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly WebView2 _webView;
    private readonly string? _initialUrl;
    private readonly bool _isPopupTarget;
    private string? _bootstrapScriptId;
    private string? _pkuArtStylesScriptId;
    private string? _pkuArtFeaturesScriptId;
    private bool _hasLocalPkuArtIcons;
    private bool? _lastNativeAutoDarkState;
    private int _portalCheckAttempts;
    private bool _initStarted;
    private bool _disposed;
    private bool _initialized;
    private CancellationTokenSource? _cornerShapeCts;
    private NativeWindowHelper.RoundedRegionState _lastCornerState;
    private readonly SemaphoreSlim _scriptSyncSemaphore = new(1, 1);
    private readonly List<(CoreWebView2DownloadOperation Operation, EventHandler<object> Handler)> _downloadSubscriptions = [];

    public string? SiteId { get; }
    public string CurrentUrl { get; private set; } = string.Empty;
    public string CurrentTitle { get; private set; }
    public bool IsLoading { get; private set; }

    /// <summary>
    /// Corner radius of the enclosing card, in device-independent pixels.
    /// Zero keeps the square corners WebView2 paints by default.
    /// </summary>
    public double CornerRadius { get; set; }

    public bool CanGoBack => _initialized && !_disposed && _webView.CoreWebView2?.CanGoBack == true;
    public bool CanGoForward => _initialized && !_disposed && _webView.CoreWebView2?.CanGoForward == true;
    public Task<CoreWebView2?> ReadyTask => _readyTcs.Task;

    public event Action<WebPageHost, string>? TitleChanged;
    public event Action<WebPageHost, string>? UrlChanged;
    public event Action<WebPageHost>? HistoryChanged;
    public event Action<WebPageHost, bool>? LoadingChanged;
    public event Action<WebPageHost>? CloseRequested;
    public event Action<string, int>? StatusMessage;
    public event Action<string>? DownloadCompleted;

    public WebPageHost(
        CoreWebView2Environment environment,
        Func<AppConfig> configGetter,
        CredentialStore credStore,
        Func<string, Task<CoreWebView2?>> openPopupWindowAsync,
        string? siteId,
        string? initialUrl,
        string? fallbackTitle = null,
        bool isPopupTarget = false)
    {
        _environment = environment;
        _configGetter = configGetter;
        _credStore = credStore;
        _openPopupWindowAsync = openPopupWindowAsync;
        _initialUrl = initialUrl;
        _isPopupTarget = isPopupTarget;
        SiteId = siteId;
        CurrentUrl = initialUrl ?? string.Empty;
        CurrentTitle = !string.IsNullOrWhiteSpace(fallbackTitle) ? fallbackTitle : "新页面";

        _webView = new WebView2();
        ApplyWebViewBackground();
        Children.Add(_webView);

        _webView.SizeChanged += (_, _) => ScheduleCornerShaping(force: false);
        _webView.IsVisibleChanged += (_, _) =>
        {
            if (_webView.IsVisible)
            {
                ScheduleCornerShaping(force: true);
            }
        };

        Loaded += (_, _) => EnsureInitStarted();
    }

    public void ReapplyCornerShaping(bool force = false) => ScheduleCornerShaping(force);

    private async void ScheduleCornerShaping(bool force = false)
    {
        _cornerShapeCts?.Cancel();
        _cornerShapeCts?.Dispose();
        _cornerShapeCts = null;

        if (_disposed || CornerRadius <= 0)
        {
            return;
        }

        if (force)
        {
            _lastCornerState = default;
        }

        var cts = new CancellationTokenSource();
        _cornerShapeCts = cts;
        var token = cts.Token;

        try
        {
            NativeWindowHelper.ApplyRoundedCorners(_webView, CornerRadius, ref _lastCornerState);

            await Dispatcher.InvokeAsync(() =>
            {
                if (!_disposed && !token.IsCancellationRequested)
                {
                    NativeWindowHelper.ApplyRoundedCorners(_webView, CornerRadius, ref _lastCornerState);
                }
            }, System.Windows.Threading.DispatcherPriority.Render);

            await Task.Delay(60, token);
            if (!_disposed && !token.IsCancellationRequested)
            {
                NativeWindowHelper.ApplyRoundedCorners(_webView, CornerRadius, ref _lastCornerState);
            }

            await Task.Delay(140, token);
            if (!_disposed && !token.IsCancellationRequested)
            {
                NativeWindowHelper.ApplyRoundedCorners(_webView, CornerRadius, ref _lastCornerState);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer layout/visibility change or disposed.
        }
        catch (Exception)
        {
            // Window may be tearing down (e.g. PointToScreen during HWND destruction).
        }
    }

    /// <summary>
    /// Must be called after this control is added to the visual tree and made Visible
    /// so WebView2 obtains an HWND immediately without stalling EnsureCoreWebView2Async.
    /// </summary>
    public void EnsureInitStarted()
    {
        if (_initStarted || _disposed)
        {
            return;
        }
        _initStarted = true;
        if (!_isPopupTarget && !string.IsNullOrWhiteSpace(_initialUrl))
        {
            SetLoading(true);
            StatusMessage?.Invoke($"正在连接 {CurrentTitle}...", 8000);
        }
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            await _webView.EnsureCoreWebView2Async(_environment);
            if (_disposed)
            {
                _readyTcs.TrySetResult(null);
                return;
            }

            var core = _webView.CoreWebView2;
            if (core is null)
            {
                _readyTcs.TrySetResult(null);
                return;
            }

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
#if DEBUG
            core.Settings.AreDevToolsEnabled = true;
#else
            core.Settings.AreDevToolsEnabled = false;
#endif
            core.Settings.IsZoomControlEnabled = true;

            ConfigureLocalPkuArtIconHost(core);
            ApplyPreferredColorScheme();

            await RegisterDocumentScriptsAsync();
            if (_disposed || _webView.CoreWebView2 is null)
            {
                _readyTcs.TrySetResult(null);
                return;
            }

            var hintUrl = !string.IsNullOrWhiteSpace(CurrentUrl) ? CurrentUrl : _initialUrl ?? string.Empty;
            if (!_isPopupTarget || !string.IsNullOrWhiteSpace(hintUrl))
            {
                await ApplyNativeAutoDarkForUrlAsync(hintUrl);
            }
            if (_disposed)
            {
                _readyTcs.TrySetResult(null);
                return;
            }

            core.DocumentTitleChanged += OnCoreDocumentTitleChanged;
            core.SourceChanged += OnCoreSourceChanged;
            core.HistoryChanged += OnCoreHistoryChanged;
            core.NavigationStarting += OnCoreNavigationStarting;
            core.DOMContentLoaded += OnCoreDomContentLoaded;
            core.NavigationCompleted += OnCoreNavigationCompleted;
            core.NewWindowRequested += OnCoreNewWindowRequested;
            core.WindowCloseRequested += OnCoreWindowCloseRequested;
            core.DownloadStarting += OnCoreDownloadStarting;
            core.ProcessFailed += OnCoreProcessFailed;

            _initialized = true;
            _readyTcs.TrySetResult(core);
            ScheduleCornerShaping();

            // For popup targets, WebView2 itself navigates args.NewWindow once deferral completes.
            var targetUrl = !string.IsNullOrWhiteSpace(CurrentUrl) ? CurrentUrl : _initialUrl;
            if (!_isPopupTarget && !string.IsNullOrWhiteSpace(targetUrl))
            {
                Navigate(targetUrl);
            }
        }
        catch (Exception ex)
        {
            _readyTcs.TrySetResult(null);
            if (_disposed)
            {
                return;
            }
            SetLoading(false);
            StatusMessage?.Invoke($"WebView2 初始化失败：{ex.Message}", 8000);
        }
    }

    private void UnsubscribeCoreEvents(CoreWebView2 core)
    {
        core.DocumentTitleChanged -= OnCoreDocumentTitleChanged;
        core.SourceChanged -= OnCoreSourceChanged;
        core.HistoryChanged -= OnCoreHistoryChanged;
        core.NavigationStarting -= OnCoreNavigationStarting;
        core.DOMContentLoaded -= OnCoreDomContentLoaded;
        core.NavigationCompleted -= OnCoreNavigationCompleted;
        core.NewWindowRequested -= OnCoreNewWindowRequested;
        core.WindowCloseRequested -= OnCoreWindowCloseRequested;
        core.DownloadStarting -= OnCoreDownloadStarting;
        core.ProcessFailed -= OnCoreProcessFailed;

        foreach (var (operation, handler) in _downloadSubscriptions)
        {
            try
            {
                operation.StateChanged -= handler;
            }
            catch
            {
                // Ignore teardown races on finished downloads
            }
        }
        _downloadSubscriptions.Clear();
    }

    private void OnCoreDocumentTitleChanged(object? sender, object e)
    {
        if (!_disposed && _webView.CoreWebView2 is { } core)
        {
            UpdateTitleFromCore(core);
        }
    }

    private void OnCoreSourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e)
    {
        var core = _webView.CoreWebView2;
        if (_disposed || core is null)
        {
            return;
        }
        CurrentUrl = core.Source ?? string.Empty;
        if (!ScriptEngine.IsIaaaLoginUrl(CurrentUrl))
        {
            _iaaaGuard.Reset();
        }
        UrlChanged?.Invoke(this, CurrentUrl);
        HistoryChanged?.Invoke(this);
        _ = ApplyNativeAutoDarkForUrlAsync(CurrentUrl);
    }

    private void OnCoreHistoryChanged(object? sender, object e)
    {
        if (!_disposed)
        {
            HistoryChanged?.Invoke(this);
        }
    }

    private void OnCoreNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (_disposed)
        {
            return;
        }
        SetLoading(true);
        if (!string.IsNullOrWhiteSpace(e.Uri))
        {
            _ = ApplyNativeAutoDarkForUrlAsync(e.Uri);
        }
    }

    private void OnCoreDomContentLoaded(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
    {
        if (!_disposed && _webView.CoreWebView2 is { } core)
        {
            UpdateTitleFromCore(core);
        }
    }

    private async void OnCoreNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        try
        {
            SetLoading(false);
            HistoryChanged?.Invoke(this);
            ScheduleCornerShaping();
            var core = _webView.CoreWebView2;
            if (_disposed || core is null)
            {
                return;
            }

            UpdateTitleFromCore(core, allowUrlFallback: true);

            if (!e.IsSuccess)
            {
                if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    StatusMessage?.Invoke(FormatNavigationError(e.WebErrorStatus), 7000);
                }
                return;
            }

            await OnNavigationCompletedAsync();
        }
        catch
        {
            // Never propagate async void exceptions from navigation callbacks
        }
    }

    private async void OnCoreNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        try
        {
            if (_disposed)
            {
                return;
            }
            var childCore = await _openPopupWindowAsync(e.Uri ?? string.Empty);
            if (!_disposed && childCore is not null)
            {
                e.NewWindow = childCore;
                e.Handled = true;
            }
        }
        catch
        {
            // Fall back to default handling if popup creation fails
        }
        finally
        {
            try
            {
                deferral.Complete();
            }
            catch
            {
                // Deferral may already be completed or invalid during teardown
            }
        }
    }

    private void OnCoreWindowCloseRequested(object? sender, object e)
    {
        if (!_disposed)
        {
            CloseRequested?.Invoke(this);
        }
    }

    private void OnCoreDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        if (_disposed)
        {
            return;
        }
        var fileName = Path.GetFileName(e.ResultFilePath);
        StatusMessage?.Invoke($"正在下载：{fileName}...", 4000);
        var op = e.DownloadOperation;
        void OnDownloadStateChanged(object? _, object __)
        {
            if (_disposed || op.State == CoreWebView2DownloadState.Completed || op.State == CoreWebView2DownloadState.Interrupted)
            {
                op.StateChanged -= OnDownloadStateChanged;
                _downloadSubscriptions.RemoveAll(x => ReferenceEquals(x.Operation, op));
            }
            if (_disposed)
            {
                return;
            }
            if (op.State == CoreWebView2DownloadState.Completed)
            {
                var folder = Path.GetDirectoryName(op.ResultFilePath) ?? string.Empty;
                StatusMessage?.Invoke($"下载完成：{Path.GetFileName(op.ResultFilePath)}", 6000);
                DownloadCompleted?.Invoke(folder);
            }
            else if (op.State == CoreWebView2DownloadState.Interrupted)
            {
                StatusMessage?.Invoke($"下载中断：{fileName}", 5000);
            }
        }
        _downloadSubscriptions.Add((op, OnDownloadStateChanged));
        op.StateChanged += OnDownloadStateChanged;
    }

    private void OnCoreProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }
        SetLoading(false);
        StatusMessage?.Invoke("浏览器渲染进程异常退出，可按 Ctrl+R 刷新恢复页面", 10000);
    }

    private void ConfigureLocalPkuArtIconHost(CoreWebView2 core)
    {
        var iconDir = PkuArtEngine.ResolveLocalIconDirectory();
        if (iconDir is null)
        {
            _hasLocalPkuArtIcons = false;
            return;
        }

        try
        {
            core.SetVirtualHostNameToFolderMapping(
                PkuArtEngine.VirtualIconHost,
                iconDir,
                CoreWebView2HostResourceAccessKind.Allow);
            _hasLocalPkuArtIcons = true;
        }
        catch
        {
            _hasLocalPkuArtIcons = false;
        }
    }

    private void SetLoading(bool loading)
    {
        if (IsLoading == loading)
        {
            return;
        }
        IsLoading = loading;
        LoadingChanged?.Invoke(this, loading);
    }

    private void UpdateTitleFromCore(CoreWebView2 core, bool allowUrlFallback = false)
    {
        var docTitle = core.DocumentTitle?.Trim();
        if (!string.IsNullOrEmpty(docTitle) && !string.Equals(docTitle, "about:blank", StringComparison.OrdinalIgnoreCase))
        {
            if (CurrentTitle != docTitle)
            {
                CurrentTitle = docTitle;
                TitleChanged?.Invoke(this, CurrentTitle);
            }
            return;
        }

        if (allowUrlFallback && (string.IsNullOrWhiteSpace(CurrentTitle) || CurrentTitle == "加载中..."))
        {
            var src = core.Source ?? CurrentUrl;
            var fallback = Uri.TryCreate(src, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
                ? uri.Host
                : "新页面";
            CurrentTitle = fallback;
            TitleChanged?.Invoke(this, CurrentTitle);
        }
    }

    public void Navigate(string url)
    {
        var clean = AppConfig.NormalizeHttpUrl(url);
        if (clean is null)
        {
            StatusMessage?.Invoke("已拦截非法网址：仅允许 http:// 或 https:// 地址", 5000);
            return;
        }
        CurrentUrl = clean;
        if (_initialized && !_disposed && _webView.CoreWebView2 is not null)
        {
            _ = ApplyNativeAutoDarkForUrlAsync(clean);
            _webView.CoreWebView2.Navigate(clean);
        }
    }

    public void GoBack()
    {
        if (CanGoBack)
        {
            _webView.CoreWebView2.GoBack();
        }
    }

    public void GoForward()
    {
        if (CanGoForward)
        {
            _webView.CoreWebView2.GoForward();
        }
    }

    public void Reload()
    {
        if (_initialized && !_disposed && _webView.CoreWebView2 is not null)
        {
            _webView.CoreWebView2.Reload();
        }
    }

    public void ResetAutofillGuards()
    {
        _iaaaGuard.Reset();
        _portalLoginGuard.Reset();
    }

    public async Task SyncThemeAsync(bool reloadIfPkuArtToggled = false)
    {
        await _scriptSyncSemaphore.WaitAsync();
        try
        {
            if (_disposed)
            {
                return;
            }

            ApplyWebViewBackground();
            var core = _webView.CoreWebView2;
            if (!_initialized || core is null)
            {
                return;
            }

            ApplyPreferredColorScheme();
            await RegisterDocumentScriptsCoreAsync();
            if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
            {
                return;
            }

            var url = core.Source ?? CurrentUrl;
            _lastNativeAutoDarkState = null;
            await ApplyNativeAutoDarkForUrlAsync(url);
            if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
            {
                return;
            }

            var cfg = _configGetter();
            var liveJs = ScriptEngine.BuildLiveThemeSyncJs(cfg.Theme, cfg.WebDarkModeSync, cfg.PkuArtEnabled);
            try
            {
                await core.ExecuteScriptAsync(liveJs);
            }
            catch
            {
                // Ignore transient script execution errors during navigation
            }

            if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
            {
                return;
            }

            if (reloadIfPkuArtToggled)
            {
                core.Reload();
            }
        }
        catch
        {
            // Ignore COM errors during teardown or navigation races
        }
        finally
        {
            _scriptSyncSemaphore.Release();
        }
    }

    public async Task TriggerManualAutofillAsync()
    {
        if (!_initialized || _disposed || _webView.CoreWebView2 is null)
        {
            return;
        }

        var url = _webView.CoreWebView2.Source ?? CurrentUrl;
        if (!ScriptEngine.IsManualAutofillAllowed(url))
        {
            StatusMessage?.Invoke("仅支持在北大统一认证 / 网关 / 邮箱页面使用一键填表", 5000);
            return;
        }

        var creds = _credStore.Load();
        if (creds is null)
        {
            StatusMessage?.Invoke("尚未保存学号和密码，请先点击左下角“账号与设置”配置", 6000);
            return;
        }

        var cfg = _configGetter();
        _iaaaGuard.Reset();
        await ExecuteAutofillAsync(creds.Username, creds.Password, cfg.AutoSubmitEnabled, force: true);
    }

    public async Task<bool> ClearAllCookiesAsync()
    {
        var core = _webView.CoreWebView2;
        if (!_initialized || _disposed || core is null)
        {
            return false;
        }

        var succeeded = false;
        try
        {
            core.CookieManager.DeleteAllCookies();
            succeeded = true;
        }
        catch
        {
            // Try profile-level clearing below
        }

        try
        {
            if (!_disposed)
            {
                await core.Profile.ClearBrowsingDataAsync(
                    CoreWebView2BrowsingDataKinds.Cookies
                    | CoreWebView2BrowsingDataKinds.LocalStorage
                    | CoreWebView2BrowsingDataKinds.IndexedDb);
            }
        }
        catch
        {
            // Best-effort profile data clearing; cookie deletion may already have succeeded
        }

        return succeeded;
    }

    private void ApplyWebViewBackground()
    {
        var cfg = _configGetter();
        var darkBg = cfg.Theme == "dark" && cfg.WebDarkModeSync;
        _webView.DefaultBackgroundColor = darkBg
            ? System.Drawing.Color.FromArgb(255, 15, 17, 23) // #0F1117
            : System.Drawing.Color.White;
    }

    private void ApplyPreferredColorScheme()
    {
        if (_webView.CoreWebView2?.Profile is null)
        {
            return;
        }
        var cfg = _configGetter();
        _webView.CoreWebView2.Profile.PreferredColorScheme =
            cfg.Theme == "dark" && cfg.WebDarkModeSync
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;
    }

    private async Task ApplyNativeAutoDarkForUrlAsync(string url)
    {
        var core = _webView.CoreWebView2;
        if (_disposed || core is null)
        {
            return;
        }

        var cfg = _configGetter();
        var shouldEnable = ScriptEngine.ShouldUseNativeAutoDark(
            url,
            isDark: cfg.Theme == "dark",
            webDarkSync: cfg.WebDarkModeSync,
            pkuArtEnabled: cfg.PkuArtEnabled);

        if (_lastNativeAutoDarkState == shouldEnable)
        {
            return;
        }

        var paramJson = shouldEnable ? "{\"enabled\":true}" : "{\"enabled\":false}";
        try
        {
            await core.CallDevToolsProtocolMethodAsync("Emulation.setAutoDarkModeOverride", paramJson);
            if (!_disposed)
            {
                _lastNativeAutoDarkState = shouldEnable;
            }
        }
        catch
        {
            _lastNativeAutoDarkState = null;
        }
    }

    private async Task RegisterDocumentScriptsAsync()
    {
        await _scriptSyncSemaphore.WaitAsync();
        try
        {
            await RegisterDocumentScriptsCoreAsync();
        }
        catch
        {
            // Ignore COM errors during teardown
        }
        finally
        {
            _scriptSyncSemaphore.Release();
        }
    }

    private async Task RegisterDocumentScriptsCoreAsync()
    {
        var core = _webView.CoreWebView2;
        if (core is null || _disposed)
        {
            return;
        }

        if (!string.IsNullOrEmpty(_bootstrapScriptId))
        {
            try { core.RemoveScriptToExecuteOnDocumentCreated(_bootstrapScriptId); } catch { }
            _bootstrapScriptId = null;
        }
        if (!string.IsNullOrEmpty(_pkuArtStylesScriptId))
        {
            try { core.RemoveScriptToExecuteOnDocumentCreated(_pkuArtStylesScriptId); } catch { }
            _pkuArtStylesScriptId = null;
        }
        if (!string.IsNullOrEmpty(_pkuArtFeaturesScriptId))
        {
            try { core.RemoveScriptToExecuteOnDocumentCreated(_pkuArtFeaturesScriptId); } catch { }
            _pkuArtFeaturesScriptId = null;
        }

        var cfg = _configGetter();
        var bootstrapJs = ScriptEngine.BuildLightweightBootstrapScript(cfg.Theme, cfg.WebDarkModeSync, cfg.PkuArtEnabled);
        var bootstrapId = await core.AddScriptToExecuteOnDocumentCreatedAsync(bootstrapJs);
        if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
        {
            try { core.RemoveScriptToExecuteOnDocumentCreated(bootstrapId); } catch { }
            return;
        }
        _bootstrapScriptId = bootstrapId;

        if (cfg.PkuArtEnabled)
        {
            var initialArtDark = cfg.Theme == "dark" && cfg.WebDarkModeSync;
            var stage1Js = PkuArtEngine.BuildStage1StyleEngineScript(initialArtDark, _hasLocalPkuArtIcons);
            if (!string.IsNullOrEmpty(stage1Js))
            {
                var stage1Id = await core.AddScriptToExecuteOnDocumentCreatedAsync(stage1Js);
                if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
                {
                    try { core.RemoveScriptToExecuteOnDocumentCreated(stage1Id); } catch { }
                    return;
                }
                _pkuArtStylesScriptId = stage1Id;
            }

            var stage2Js = PkuArtEngine.BuildStage2FeaturesScript();
            if (!string.IsNullOrEmpty(stage2Js))
            {
                var stage2Id = await core.AddScriptToExecuteOnDocumentCreatedAsync(stage2Js);
                if (_disposed || !ReferenceEquals(core, _webView.CoreWebView2))
                {
                    try { core.RemoveScriptToExecuteOnDocumentCreated(stage2Id); } catch { }
                    return;
                }
                _pkuArtFeaturesScriptId = stage2Id;
            }
        }
    }

    private static string FormatNavigationError(CoreWebView2WebErrorStatus status) => status switch
    {
        CoreWebView2WebErrorStatus.Timeout => "连接超时：请检查校园网连接，或确认“校园直连模式”已开启",
        CoreWebView2WebErrorStatus.CannotConnect or CoreWebView2WebErrorStatus.ServerUnreachable => "无法连接服务器：请检查网络或代理设置",
        CoreWebView2WebErrorStatus.HostNameNotResolved => "域名解析失败：请检查本机 DNS 或网络连接",
        CoreWebView2WebErrorStatus.Disconnected => "网络连接已断开",
        CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset => "连接被中断：可按 Ctrl+R 重试",
        _ => $"页面加载未完成：{status}",
    };

    private async Task OnNavigationCompletedAsync()
    {
        var url = _webView.CoreWebView2?.Source ?? CurrentUrl;
        if (string.IsNullOrEmpty(url))
        {
            return;
        }

        var cfg = _configGetter();

        if (ScriptEngine.IsPortalUrl(url))
        {
            _portalCheckAttempts = 0;
            await Task.Delay(280);
            await CheckPortalPageAsync();
            return;
        }

        if (!ScriptEngine.IsIaaaLoginUrl(url))
        {
            StatusMessage?.Invoke("就绪", 1500);
            return;
        }

        if (!cfg.AutoLoginEnabled)
        {
            StatusMessage?.Invoke("检测到 IAAA 登录页（自动登录已关闭，可点击左上角 ⚡ 一键填表）", 5000);
            return;
        }

        var creds = _credStore.Load();
        if (creds is null)
        {
            StatusMessage?.Invoke("检测到 IAAA 登录页，在左下角配置学号密码后即可自动登录", 5000);
            return;
        }

        if (!_iaaaGuard.CanAutoTrigger(url))
        {
            return;
        }

        _iaaaGuard.RecordAttempt(url);
        await Task.Delay(220);
        if (!_disposed)
        {
            await ExecuteAutofillAsync(creds.Username, creds.Password, cfg.AutoSubmitEnabled, force: false);
        }
    }

    private async Task CheckPortalPageAsync()
    {
        if (_disposed || !_initialized || _webView.CoreWebView2 is null)
        {
            return;
        }

        var url = _webView.CoreWebView2.Source ?? string.Empty;
        if (!ScriptEngine.IsPortalUrl(url))
        {
            return;
        }

        var cfg = _configGetter();
        var canAutoClick = cfg.AutoLoginEnabled
            && _credStore.HasCredentials()
            && _portalLoginGuard.CanAutoTrigger(url);

        try
        {
            var raw = await _webView.CoreWebView2.ExecuteScriptAsync(ScriptEngine.BuildPortalHelperJs(canAutoClick));
            var jsonString = JsonSerializer.Deserialize<string>(raw);
            if (string.IsNullOrEmpty(jsonString))
            {
                return;
            }
            using var doc = JsonDocument.Parse(jsonString);
            var status = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : null;

            switch (status)
            {
                case "switched_zh":
                    StatusMessage?.Invoke("已自动切换门户界面为简体中文", 3000);
                    break;
                case "clicked_login":
                    _portalLoginGuard.RecordAttempt(url);
                    StatusMessage?.Invoke("检测到门户未登录，正在自动跳转 IAAA 认证...", 4000);
                    break;
                case "navigated_biz_center":
                    StatusMessage?.Invoke("已直达校内信息门户 · 信息服务", 3000);
                    break;
                case "already_logged_in":
                    _portalLoginGuard.Reset();
                    break;
                case "waiting" when _portalCheckAttempts < 6:
                    _portalCheckAttempts++;
                    await Task.Delay(360);
                    await CheckPortalPageAsync();
                    break;
            }
        }
        catch
        {
            // Ignore transient DOM script errors while SPA redirects
        }
    }

    private async Task ExecuteAutofillAsync(string username, string password, bool autoSubmit, bool force)
    {
        var core = _webView.CoreWebView2;
        if (_disposed || !_initialized || core is null)
        {
            return;
        }

        var currentUrl = core.Source ?? string.Empty;
        if (force)
        {
            if (!ScriptEngine.IsManualAutofillAllowed(currentUrl))
            {
                return;
            }
        }
        else if (!ScriptEngine.IsIaaaLoginUrl(currentUrl))
        {
            return;
        }

        try
        {
            var js = ScriptEngine.BuildAutofillJs(username, password, autoSubmit, force, iaaaOnly: !force);
            var raw = await core.ExecuteScriptAsync(js);
            if (_disposed)
            {
                return;
            }
            var jsonString = JsonSerializer.Deserialize<string>(raw);
            if (string.IsNullOrEmpty(jsonString))
            {
                return;
            }
            using var doc = JsonDocument.Parse(jsonString);
            var status = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : string.Empty;
            var detail = doc.RootElement.TryGetProperty("detail", out var dt) ? dt.GetString() : string.Empty;

            switch (status)
            {
                case "submitted":
                    StatusMessage?.Invoke("IAAA 自动登录已触发...", 4000);
                    break;
                case "filled_only":
                    StatusMessage?.Invoke(string.IsNullOrEmpty(detail) ? "已自动填充学号与密码" : detail, 4000);
                    break;
                case "needs_verification":
                    StatusMessage?.Invoke($"需要人工验证：{detail}", 8000);
                    break;
                case "error_shown":
                    StatusMessage?.Invoke($"登录页提示异常，已暂停自动提交：{detail}", 8000);
                    break;
                case "no_form":
                    StatusMessage?.Invoke("当前页面未检测到可填充的登录表单", 3500);
                    break;
                case "blocked_host":
                    StatusMessage?.Invoke("当前页面域名校验未通过，已阻止自动填表", 4000);
                    break;
            }
        }
        catch
        {
            // Ignore execution exceptions if page navigated away mid-flight
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _cornerShapeCts?.Cancel();
        _cornerShapeCts?.Dispose();
        _cornerShapeCts = null;
        _readyTcs.TrySetResult(null);
        try
        {
            if (_webView.CoreWebView2 is { } core)
            {
                UnsubscribeCoreEvents(core);
            }
        }
        catch
        {
            // Ignore unbind errors during teardown
        }
        try
        {
            _webView.Dispose();
        }
        catch
        {
            // Ignore dispose errors during shutdown
        }
    }
}
