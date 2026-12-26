using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using PKUDesktop.Controls;
using PKUDesktop.Models;
using PKUDesktop.Services;

namespace PKUDesktop.Views;

public partial class MainWindow : Window
{
    private readonly AppConfig _config;
    private readonly CredentialStore _credStore;
    private readonly string _persistedTheme;
    private readonly string? _startupSiteOverrideId;
    private bool _themeStartupOverrideActive;
    private readonly ModuleLruManager _lru = new();
    private readonly Dictionary<string, NavItemVisual> _navVisuals = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _statusResetTimer;

    private CoreWebView2Environment? _webEnv;
    private Task<CoreWebView2Environment?>? _webEnvTask;
    private HomePageView? _homePageView;
    private string? _activeModuleId;
    private int _moduleOpenSeq;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Drawing.Icon? _ownedTrayIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;
    private string? _lastDownloadDir;
    private bool _forceQuit;
    private bool _isCompactLayout;

    private bool EffectiveSidebarCollapsed => _config.SidebarCollapsed || _isCompactLayout;

    private sealed record NavItemVisual(
        System.Windows.Controls.Button Button,
        Border IndicatorBar,
        Border IconBadge,
        TextBlock IconText,
        TextBlock TitleText,
        Ellipse CacheDot);

    public MainWindow(AppConfig config, CredentialStore credStore, StartupOptions? startupOptions = null)
    {
        _config = config;
        _credStore = credStore;
        _persistedTheme = config.Theme;
        _startupSiteOverrideId = startupOptions?.SiteId;
        _themeStartupOverrideActive = startupOptions?.Theme is not null;
        if (startupOptions?.Theme is string overrideTheme)
        {
            _config.Theme = overrideTheme;
        }

        InitializeComponent();

        var workArea = SystemParameters.WorkArea;
        Width = Math.Clamp(_config.WindowWidth, MinWidth, Math.Max(MinWidth, workArea.Width - 40));
        Height = Math.Clamp(_config.WindowHeight, MinHeight, Math.Max(MinHeight, workArea.Height - 40));

        _statusResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _statusResetTimer.Tick += (_, _) =>
        {
            _statusResetTimer.Stop();
            StatusText.Text = "就绪";
        };

        SourceInitialized += (_, _) => ApplyNativeTitleBarTheme();
        StateChanged += (_, _) => ActivePage?.ReapplyCornerShaping(force: true);
        DpiChanged += (_, _) => ActivePage?.ReapplyCornerShaping(force: true);
        SizeChanged += MainWindow_SizeChanged;
        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }
        var prevEffective = EffectiveSidebarCollapsed;
        if (!_isCompactLayout && ActualWidth < 1140)
        {
            _isCompactLayout = true;
        }
        else if (_isCompactLayout && ActualWidth >= 1200)
        {
            _isCompactLayout = false;
        }
        if (prevEffective != EffectiveSidebarCollapsed)
        {
            ApplySidebarCollapsed(EffectiveSidebarCollapsed);
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            SetupTrayIcon();
            RebuildSidebar();
            _isCompactLayout = ActualWidth > 0 && ActualWidth < 1140;
            ApplySidebarCollapsed(EffectiveSidebarCollapsed);
            UpdateThemeButtonLabel();
            UpdateCredentialBadge();
            UpdateCacheBadge();
            SyncNavControls();

            var startup = ResolveStartupSite();
            await OpenModuleAsync(startup, forceReload: false);
        }
        catch (Exception ex)
        {
            ShowStatus($"初始化失败：{ex.Message}", 8000);
        }
    }

    private SiteItem ResolveStartupSite()
    {
        if (!string.IsNullOrWhiteSpace(_startupSiteOverrideId))
        {
            var match = _config.Sites.FirstOrDefault(s =>
                string.Equals(s.Id, _startupSiteOverrideId, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }
        return _config.GetStartupSite();
    }

    private void SaveConfigPreservingStartupOverrides()
    {
        var runtimeTheme = _config.Theme;
        if (_themeStartupOverrideActive)
        {
            _config.Theme = _persistedTheme;
        }
        try
        {
            _config.Save();
        }
        finally
        {
            _config.Theme = runtimeTheme;
        }
    }

    private Task<CoreWebView2Environment?> EnsureWebEnvironmentAsync()
    {
        if (_webEnv is not null)
        {
            return Task.FromResult<CoreWebView2Environment?>(_webEnv);
        }

        _webEnvTask ??= CreateWebEnvironmentCoreAsync();
        return _webEnvTask;
    }

    private async Task<CoreWebView2Environment?> CreateWebEnvironmentCoreAsync()
    {
        try
        {
            var options = new CoreWebView2EnvironmentOptions(
                additionalBrowserArguments: _config.BuildWebView2BrowserArguments(),
                language: "zh-CN");
            _webEnv = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: AppConfig.GetWebView2ProfileDir(),
                options: options);
            return _webEnv;
        }
        catch (Exception ex)
        {
            _webEnvTask = null;
            System.Windows.MessageBox.Show(
                this,
                $"初始化 Microsoft Edge WebView2 运行时失败：{ex.Message}",
                "PKU Desktop",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return null;
        }
    }

    private void ApplyNativeTitleBarTheme()
    {
        NativeWindowHelper.ApplyTitleBarTheme(this, _config.Theme == "dark");
    }

    private void SetupTrayIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var iconStream = asm.GetManifestResourceStream("PKUDesktop.Assets.pku_desktop.ico");
            System.Drawing.Icon drawingIcon;
            if (iconStream is not null)
            {
                drawingIcon = new System.Drawing.Icon(iconStream);
                _ownedTrayIcon = drawingIcon;
            }
            else
            {
                drawingIcon = System.Drawing.SystemIcons.Application;
            }

            var menu = new System.Windows.Forms.ContextMenuStrip();
            _trayMenu = menu;
            menu.Items.Add("显示主窗口", null, (_, _) => SafeDispatch(RestoreFromTray));
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("退出 PKU Desktop", null, (_, _) => SafeDispatch(QuitCompletely));

            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = drawingIcon,
                Text = "PKU Desktop · 北京大学桌面客户端",
                ContextMenuStrip = menu,
                Visible = true,
            };
            _trayIcon.DoubleClick += (_, _) => SafeDispatch(RestoreFromTray);
        }
        catch
        {
            _trayIcon = null;
        }
    }

    private void SafeDispatch(Action action)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }
        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    action();
                }
                catch
                {
                    // Ignore UI races during shutdown
                }
            }));
        }
        catch
        {
            // Dispatcher queue unavailable
        }
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
    }

    public void ForceQuitForSessionEnding() => _forceQuit = true;

    private void QuitCompletely()
    {
        _forceQuit = true;
        Close();
    }

    private void RebuildSidebar()
    {
        NavStackPanel.Children.Clear();
        _navVisuals.Clear();

        for (var i = 0; i < _config.Sites.Count; i++)
        {
            var site = _config.Sites[i];
            var visual = CreateSidebarNavButton(site, i);
            _navVisuals[site.Id] = visual;
            NavStackPanel.Children.Add(visual.Button);
        }

        SyncSidebarVisualStates();
    }

    private NavItemVisual CreateSidebarNavButton(SiteItem site, int index)
    {
        var indicator = new Border
        {
            Width = 3,
            Height = 22,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Hidden,
        };
        indicator.SetResourceReference(Border.BackgroundProperty, "NavActiveIndicatorBrush");

        var iconText = new TextBlock
        {
            Text = site.Icon,
            FontSize = 17.5,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var iconBadge = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(8, 0, 0, 0),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = iconText,
        };
        iconBadge.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
        iconBadge.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

        var titleText = new TextBlock
        {
            Text = site.Name,
            FontSize = 16,
            Margin = new Thickness(10, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var cacheDot = new Ellipse
        {
            Width = 6,
            Height = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 2, 0),
            Visibility = Visibility.Collapsed,
            ToolTip = "已缓存于内存，点击瞬切",
        };
        cacheDot.SetResourceReference(Shape.FillProperty, "CacheDotBrush");

        var rowGrid = new Grid();
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(iconBadge, 0);
        Grid.SetColumn(titleText, 1);
        Grid.SetColumn(cacheDot, 2);

        rowGrid.Children.Add(iconBadge);
        rowGrid.Children.Add(titleText);
        rowGrid.Children.Add(cacheDot);

        var grid = new Grid();
        grid.Children.Add(rowGrid);
        grid.Children.Add(indicator);

        var tip = site.nameOrFallback();
        if (!string.IsNullOrWhiteSpace(site.Description))
        {
            tip += $"\n{site.Description}";
        }
        if (index < 9)
        {
            tip += site.IsNativeHome
                ? $"\n快捷键：Ctrl+{index + 1}（右键或拖拽图片可更换主页背景）"
                : $"\n快捷键：Ctrl+{index + 1}（右键可刷新或释放此模块缓存）";
        }

        var btn = new System.Windows.Controls.Button
        {
            Content = grid,
            ToolTip = tip,
            Margin = new Thickness(0, 2, 0, 2),
            Padding = new Thickness(10, 8, 10, 8),
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
        };

        btn.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "TextSecondaryBrush");
        btn.Template = BuildSidebarNavButtonTemplate();

        if (site.IsNativeHome)
        {
            var homeMenu = new ContextMenu();
            var uploadHomeItem = new MenuItem { Header = "更换主页图片..." };
            uploadHomeItem.Click += (_, _) => PickAndApplyCustomHomeImage();
            var resetHomeItem = new MenuItem { Header = "恢复默认未名湖插画" };
            resetHomeItem.Click += (_, _) => ResetCustomHomeImage();
            homeMenu.Items.Add(uploadHomeItem);
            homeMenu.Items.Add(resetHomeItem);
            btn.ContextMenu = homeMenu;
        }
        else
        {
            var ctxMenu = new ContextMenu();
            var reloadItem = new MenuItem { Header = "重新加载此模块" };
            reloadItem.Click += async (_, _) =>
            {
                try { await OpenModuleAsync(site, forceReload: true); }
                catch (Exception ex) { ShowStatus($"重新加载失败：{ex.Message}", 6000); }
            };
            var closeCacheItem = new MenuItem { Header = "释放此模块缓存" };
            closeCacheItem.Click += (_, _) => ReleaseModuleFromCache(site.Id);
            var openExtItem = new MenuItem { Header = "在系统浏览器中打开" };
            openExtItem.Click += (_, _) => LaunchExternalUrl(site.Url);
            ctxMenu.Items.Add(reloadItem);
            ctxMenu.Items.Add(closeCacheItem);
            ctxMenu.Items.Add(new Separator());
            ctxMenu.Items.Add(openExtItem);
            btn.ContextMenu = ctxMenu;
        }

        btn.Click += async (_, _) =>
        {
            try { await OpenModuleAsync(site, forceReload: false); }
            catch (Exception ex) { ShowStatus($"打开站点失败：{ex.Message}", 6000); }
        };

        return new NavItemVisual(btn, indicator, iconBadge, iconText, titleText, cacheDot);
    }

    private static ControlTemplate BuildSidebarNavButtonTemplate()
    {
        var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border), "Bd");
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        borderFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Stretch);
        contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        var hoverBorder = new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavHoverBgBrush")) { TargetName = "Bd" };
        hoverTrigger.Setters.Add(hoverBorder);

        var activeMulti = new MultiTrigger();
        activeMulti.Conditions.Add(new Condition(FrameworkElement.TagProperty, "Active"));
        activeMulti.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavActiveBgBrush")) { TargetName = "Bd" });

        template.Triggers.Add(hoverTrigger);
        template.Triggers.Add(activeMulti);
        return template;
    }

    private static ControlTemplate BuildSubTabCloseButtonTemplate()
    {
        var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border), "CloseBd");
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavHoverBgBrush")) { TargetName = "CloseBd" });
        hoverTrigger.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, new DynamicResourceExtension("TextPrimaryBrush")));
        template.Triggers.Add(hoverTrigger);
        return template;
    }

    private async Task OpenModuleAsync(SiteItem site, bool forceReload)
    {
        var openSeq = ++_moduleOpenSeq;
        if (site.IsNativeHome)
        {
            ShowHomePage(site);
            return;
        }

        var env = await EnsureWebEnvironmentAsync();
        if (env is null || openSeq != _moduleOpenSeq)
        {
            return;
        }

        if (forceReload)
        {
            RemoveModuleVisuals(site.Id);
            _lru.Remove(site.Id);
        }

        var existing = _lru.TryGet(site.Id);
        if (existing is not null)
        {
            // Instant 0ms switch from LRU cache
            _lru.TouchOrAdd(existing, _config.MaxCachedModules);
            ShowSession(existing);
            SyncSidebarVisualStates();
            UpdateCacheBadge();
            return;
        }

        var session = new ModuleSession(site.Id, site.Name);
        var host = CreatePageHost(site.Id, site.Url, fallbackTitle: site.Name, isPopupTarget: false);
        session.Pages.Add(host);
        session.ActiveIndex = 0;

        // Detach evicted modules from WPF visual tree BEFORE disposing their WebView2 HWND
        _lru.TouchOrAdd(session, _config.MaxCachedModules, evicted => RemoveModuleVisuals(evicted.ModuleId));

        WebContentHost.Children.Add(host);
        ShowSession(session);
        host.EnsureInitStarted();
        SyncSidebarVisualStates();
        UpdateCacheBadge();
    }

    private void ShowHomePage(SiteItem site)
    {
        if (_homePageView is null)
        {
            _homePageView = new HomePageView(_config.CustomHomeImagePath);
            _homePageView.UploadRequested += PickAndApplyCustomHomeImage;
            _homePageView.ResetRequested += ResetCustomHomeImage;
            _homePageView.ImageFileDropped += ApplyCustomHomeImageFile;
            WebContentHost.Children.Add(_homePageView);
        }

        _activeModuleId = site.Id;
        foreach (UIElement child in WebContentHost.Children)
        {
            child.Visibility = ReferenceEquals(child, _homePageView) ? Visibility.Visible : Visibility.Collapsed;
        }

        LoadingBar.Visibility = Visibility.Collapsed;
        SubTabBarBorder.Visibility = Visibility.Collapsed;
        AddressBox.Text = AppConfig.NativeHomeUrl;
        _statusResetTimer.Stop();
        StatusText.Text = string.IsNullOrWhiteSpace(_config.CustomHomeImagePath)
            ? "主页 · 未名湖与博雅塔（右键或拖入图片可自定义背景）"
            : "主页 · 自定义背景（右键或拖入图片可更换）";
        SyncSidebarVisualStates();
        SyncNavControls();
        UpdateCacheBadge();
    }

    private void PickAndApplyCustomHomeImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择主页图片",
            Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) == true)
        {
            ApplyCustomHomeImageFile(dialog.FileName);
        }
    }

    private void ApplyCustomHomeImageFile(string sourcePath)
    {
        try
        {
            var savedPath = HomePageView.ImportCustomImage(sourcePath);
            _config.CustomHomeImagePath = savedPath;
            SaveConfigPreservingStartupOverrides();
            _homePageView?.ReloadArtwork(savedPath);
            ShowStatus($"主页图片已更换：{System.IO.Path.GetFileName(sourcePath)}", 4000);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"更换主页图片失败：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ResetCustomHomeImage()
    {
        _config.CustomHomeImagePath = string.Empty;
        SaveConfigPreservingStartupOverrides();
        HomePageView.CleanupOldCustomImages();
        _homePageView?.ReloadArtwork(null);
        ShowStatus("已恢复默认未名湖与博雅塔主页插画", 3500);
    }

    private void ReleaseModuleFromCache(string moduleId)
    {
        var wasActive = string.Equals(_activeModuleId, moduleId, StringComparison.OrdinalIgnoreCase);
        RemoveModuleVisuals(moduleId);
        _lru.Remove(moduleId);

        if (wasActive)
        {
            var next = _lru.ActiveSession;
            if (next is not null)
            {
                ShowSession(next);
            }
            else
            {
                _ = OpenModuleAsync(ResolveStartupSite(), forceReload: false);
            }
        }

        SyncSidebarVisualStates();
        UpdateCacheBadge();
    }

    private void RemoveModuleVisuals(string moduleId)
    {
        var toRemove = WebContentHost.Children
            .OfType<WebPageHost>()
            .Where(h => string.Equals(h.SiteId, moduleId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var host in toRemove)
        {
            WebContentHost.Children.Remove(host);
        }
    }

    private WebPageHost CreatePageHost(
        string moduleId,
        string? initialUrl,
        string? fallbackTitle = null,
        bool isPopupTarget = false)
    {
        var host = new WebPageHost(
            _webEnv!,
            () => _config,
            _credStore,
            popupUrl => OpenPopupInActiveModuleAsync(moduleId, popupUrl),
            moduleId,
            initialUrl,
            fallbackTitle,
            isPopupTarget);

        host.CornerRadius = ContentCornerRadius;

        host.TitleChanged += (sender, title) => SafeDispatch(() =>
        {
            if (sender == ActivePage || (_activeModuleId is not null && _lru.TryGet(_activeModuleId)?.Pages.Contains(sender) == true))
            {
                RebuildSubTabBar();
            }
        });

        host.UrlChanged += (sender, url) => SafeDispatch(() =>
        {
            if (sender == ActivePage)
            {
                AddressBox.Text = url;
                SyncNavControls();
            }
        });

        host.HistoryChanged += sender => SafeDispatch(() =>
        {
            if (sender == ActivePage)
            {
                SyncNavControls();
            }
        });

        host.LoadingChanged += (sender, isLoading) => SafeDispatch(() =>
        {
            if (sender == ActivePage)
            {
                LoadingBar.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
            }
        });

        host.CloseRequested += sender => SafeDispatch(() =>
        {
            var ownerSession = _lru.AllSessions.FirstOrDefault(s => s.Pages.Contains(sender));
            if (ownerSession is not null)
            {
                var idx = ownerSession.Pages.IndexOf(sender);
                if (idx >= 0)
                {
                    CloseSubTab(ownerSession, idx);
                }
            }
        });

        host.StatusMessage += (msg, timeoutMs) => SafeDispatch(() => ShowStatus(msg, timeoutMs));

        host.DownloadCompleted += folder => SafeDispatch(() =>
        {
            _lastDownloadDir = folder;
            OpenDownloadDirButton.Visibility = Visibility.Visible;
        });

        return host;
    }

    private async Task<CoreWebView2?> OpenPopupInActiveModuleAsync(string moduleId, string urlHint)
    {
        var session = _lru.TryGet(moduleId);
        if (session is null || _webEnv is null)
        {
            return null;
        }

        var fallback = Uri.TryCreate(urlHint, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host
            : "新标签页";

        var previousActiveIndex = session.ActiveIndex;
        var childHost = CreatePageHost(
            session.ModuleId,
            initialUrl: urlHint,
            fallbackTitle: fallback,
            isPopupTarget: true);

        session.Pages.Add(childHost);
        session.ActiveIndex = session.Pages.Count - 1;
        WebContentHost.Children.Add(childHost);
        ShowSession(session);
        childHost.EnsureInitStarted();

        // Wait up to 8s for child CoreWebView2 to initialize so args.NewWindow handoff never deadlocks
        var completed = await Task.WhenAny(childHost.ReadyTask, Task.Delay(8000));
        var core = completed == childHost.ReadyTask ? await childHost.ReadyTask : null;
        if (core is null)
        {
            session.Pages.Remove(childHost);
            WebContentHost.Children.Remove(childHost);
            childHost.Dispose();
            session.ActiveIndex = session.Pages.Count == 0
                ? 0
                : Math.Clamp(previousActiveIndex, 0, session.Pages.Count - 1);
            if (!IsHomeActive && string.Equals(_activeModuleId, session.ModuleId, StringComparison.OrdinalIgnoreCase))
            {
                ShowSession(session);
            }
            return null;
        }
        return core;
    }

    private bool IsHomeActive => _homePageView is not null && _homePageView.Visibility == Visibility.Visible;

    private ModuleSession? ActiveModuleSession =>
        !IsHomeActive && !string.IsNullOrWhiteSpace(_activeModuleId) ? _lru.TryGet(_activeModuleId) : null;

    private WebPageHost? ActivePage => ActiveModuleSession?.ActivePage;

    private double ContentCornerRadius =>
        Math.Max(0, ContentCard.CornerRadius.TopLeft - ContentCard.BorderThickness.Left);

    private void ContentCardInner_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ContentCardInner.Clip = new RectangleGeometry(
            new Rect(0, 0, e.NewSize.Width, e.NewSize.Height),
            ContentCornerRadius,
            ContentCornerRadius);
    }

    private void ShowSession(ModuleSession session)
    {
        _activeModuleId = session.ModuleId;
        var targetPage = session.ActivePage;
        foreach (UIElement child in WebContentHost.Children)
        {
            child.Visibility = ReferenceEquals(child, targetPage) ? Visibility.Visible : Visibility.Collapsed;
        }

        LoadingBar.Visibility = targetPage?.IsLoading == true ? Visibility.Visible : Visibility.Collapsed;
        AddressBox.Text = targetPage?.CurrentUrl ?? string.Empty;
        _statusResetTimer.Stop();
        StatusText.Text = targetPage?.IsLoading == true ? $"正在连接 {session.ModuleName}..." : "就绪";
        RebuildSubTabBar();
        SyncNavControls();
        targetPage?.ReapplyCornerShaping(force: true);
    }

    private void RebuildSubTabBar()
    {
        SubTabPanel.Children.Clear();
        var session = ActiveModuleSession;
        if (session is null || session.Pages.Count <= 1)
        {
            SubTabBarBorder.Visibility = Visibility.Collapsed;
            return;
        }

        SubTabBarBorder.Visibility = Visibility.Visible;
        for (var i = 0; i < session.Pages.Count; i++)
        {
            var idx = i;
            var page = session.Pages[i];
            var isSelected = i == session.ActiveIndex;

            var pill = new Border
            {
                CornerRadius = new CornerRadius(9, 9, 0, 0),
                Padding = new Thickness(12, 6, 8, 6),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                BorderThickness = isSelected ? new Thickness(0, 2, 0, 0) : new Thickness(0),
            };
            pill.SetResourceReference(Border.BackgroundProperty, isSelected ? "TabActiveBgBrush" : "TabInactiveBgBrush");
            if (isSelected)
            {
                pill.SetResourceReference(Border.BorderBrushProperty, "NavActiveIndicatorBrush");
            }

            var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var label = new TextBlock
            {
                Text = ShortenTitle(page.CurrentTitle),
                FontSize = 15,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 220,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, isSelected ? "TextPrimaryBrush" : "TextSecondaryBrush");

            var closeBtn = new System.Windows.Controls.Button
            {
                Content = "✕",
                FontSize = 12.5,
                Width = 22,
                Height = 22,
                Margin = new Thickness(8, 0, 0, 0),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "关闭此子标签页",
                Template = BuildSubTabCloseButtonTemplate(),
            };
            closeBtn.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "TextMutedBrush");
            closeBtn.Click += (s, ev) =>
            {
                ev.Handled = true;
                CloseSubTab(session, idx);
            };

            row.Children.Add(label);
            row.Children.Add(closeBtn);
            pill.Child = row;
            pill.MouseLeftButtonDown += (_, _) =>
            {
                session.ActiveIndex = idx;
                ShowSession(session);
            };

            SubTabPanel.Children.Add(pill);
        }
    }

    private void CloseSubTab(ModuleSession session, int index)
    {
        if (index < 0 || index >= session.Pages.Count)
        {
            return;
        }
        if (session.Pages.Count <= 1)
        {
            return;
        }

        var page = session.Pages[index];
        session.Pages.RemoveAt(index);
        WebContentHost.Children.Remove(page);
        page.Dispose();

        if (index < session.ActiveIndex)
        {
            session.ActiveIndex--;
        }
        session.ActiveIndex = Math.Clamp(session.ActiveIndex, 0, session.Pages.Count - 1);
        if (!IsHomeActive && string.Equals(_activeModuleId, session.ModuleId, StringComparison.OrdinalIgnoreCase))
        {
            ShowSession(session);
        }
    }

    private void SyncSidebarVisualStates()
    {
        var activeId = _activeModuleId;
        foreach (var (siteId, visual) in _navVisuals)
        {
            var isActive = string.Equals(siteId, activeId, StringComparison.OrdinalIgnoreCase);
            var isCached = _lru.Contains(siteId);

            visual.Button.Tag = isActive ? "Active" : null;
            visual.IndicatorBar.Visibility = isActive ? Visibility.Visible : Visibility.Hidden;
            visual.TitleText.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
            visual.IconBadge.SetResourceReference(Border.BackgroundProperty, isActive ? "AccentSoftBrush" : "SurfaceElevatedBrush");
            visual.IconBadge.SetResourceReference(Border.BorderBrushProperty, isActive ? "AccentBrush" : "BorderSubtleBrush");
            visual.Button.SetResourceReference(
                System.Windows.Controls.Control.ForegroundProperty,
                isActive ? "NavActiveTextBrush" : "TextSecondaryBrush");

            visual.CacheDot.Visibility = isCached && !EffectiveSidebarCollapsed
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void SyncNavControls()
    {
        var page = ActivePage;
        BackButton.IsEnabled = page?.CanGoBack == true;
        ForwardButton.IsEnabled = page?.CanGoForward == true;
        ReloadButton.IsEnabled = page is not null;

        var highlightAutofill = page is not null && ScriptEngine.IsManualAutofillAllowed(page.CurrentUrl);
        AutofillButton.Tag = highlightAutofill ? "Highlight" : null;
    }

    private void ApplySidebarCollapsed(bool collapsed)
    {
        SidebarColumn.Width = new GridLength(collapsed ? 74 : 246);
        SidebarInnerGrid.Margin = collapsed ? new Thickness(8, 12, 8, 10) : new Thickness(10, 12, 10, 10);
        BrandHeaderBorder.Padding = collapsed ? new Thickness(6, 9, 6, 9) : new Thickness(10, 9, 10, 9);
        BrandTextColumn.Width = new GridLength(1, GridUnitType.Star);
        BrandTextPanel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        BrandBadge.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumn(CollapseButton, collapsed ? 0 : 2);
        Grid.SetColumnSpan(CollapseButton, collapsed ? 3 : 1);
        CollapseButton.HorizontalAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Right;
        CollapseButton.Content = collapsed ? "▶" : "◀";

        var controlFontSize = collapsed ? 14.5 : 17;
        var controlHeight = collapsed ? 28 : 34;
        foreach (var ctrlBtn in new[] { BackButton, ForwardButton, ReloadButton, AutofillButton })
        {
            ctrlBtn.FontSize = controlFontSize;
            ctrlBtn.Height = controlHeight;
        }

        // Switch navigation control bar between 1x4 horizontal pill and 2x2 compact grid
        if (collapsed)
        {
            NavControlGrid.ColumnDefinitions[2].Width = new GridLength(0);
            NavControlGrid.ColumnDefinitions[3].Width = new GridLength(0);
            Grid.SetRow(BackButton, 0); Grid.SetColumn(BackButton, 0);
            Grid.SetRow(ForwardButton, 0); Grid.SetColumn(ForwardButton, 1);
            Grid.SetRow(ReloadButton, 1); Grid.SetColumn(ReloadButton, 0);
            Grid.SetRow(AutofillButton, 1); Grid.SetColumn(AutofillButton, 1);
        }
        else
        {
            NavControlGrid.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
            NavControlGrid.ColumnDefinitions[3].Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(BackButton, 0); Grid.SetColumn(BackButton, 0);
            Grid.SetRow(ForwardButton, 0); Grid.SetColumn(ForwardButton, 1);
            Grid.SetRow(ReloadButton, 0); Grid.SetColumn(ReloadButton, 2);
            Grid.SetRow(AutofillButton, 0); Grid.SetColumn(AutofillButton, 3);
        }

        foreach (var visual in _navVisuals.Values)
        {
            visual.TitleText.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            visual.Button.Padding = collapsed ? new Thickness(4, 8, 4, 8) : new Thickness(10, 8, 10, 8);
            Grid.SetColumnSpan(visual.IconBadge, collapsed ? 3 : 1);
            visual.IconBadge.Margin = collapsed ? new Thickness(0) : new Thickness(8, 0, 0, 0);
            visual.IconBadge.HorizontalAlignment = collapsed
                ? System.Windows.HorizontalAlignment.Center
                : System.Windows.HorizontalAlignment.Left;
        }

        ManageSitesButton.Content = collapsed ? "＋" : "＋  管理站点";
        ManageSitesButton.HorizontalContentAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;

        SettingsButton.Content = collapsed ? "⚙" : "⚙  账号与设置";
        SettingsButton.HorizontalContentAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;

        ThemeButton.HorizontalContentAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;

        UpdateThemeButtonLabel();
        SyncSidebarVisualStates();
        ActivePage?.ReapplyCornerShaping(force: true);
    }

    private void UpdateThemeButtonLabel()
    {
        if (EffectiveSidebarCollapsed)
        {
            ThemeButton.Content = _config.Theme == "dark" ? "☀" : "🌙";
        }
        else
        {
            ThemeButton.Content = _config.Theme == "dark" ? "☀  浅色模式" : "🌙  深色模式";
        }
    }

    private void UpdateCredentialBadge()
    {
        if (_credStore.HasCredentials())
        {
            var mode = _config.AutoLoginEnabled
                ? (_config.AutoSubmitEnabled ? "自动填表并登录" : "自动填表")
                : "手动一键填表";
            CredentialBadgeText.Text = $"🔒 系统凭据已配置 · {mode}";
        }
        else
        {
            CredentialBadgeText.Text = "🔓 未配置凭据（左下角设置）";
        }
    }

    private void UpdateCacheBadge()
    {
        var netMode = _config.BypassSystemProxy ? "校园直连" : "系统代理";
        CacheBadgeText.Text = $"{netMode} · 瞬切缓存 {_lru.CachedCount}/{_config.MaxCachedModules}";
    }

    private void ShowStatus(string message, int durationMs = 4000)
    {
        StatusText.Text = message;
        _statusResetTimer.Stop();
        _statusResetTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1500, durationMs));
        _statusResetTimer.Start();
    }

    private async Task SyncAllWebThemesAsync(bool reloadIfPkuArtToggled = false)
    {
        ThemeService.ApplyTheme(_config.Theme);
        ApplyNativeTitleBarTheme();
        UpdateThemeButtonLabel();

        var tasks = _lru.AllSessions
            .SelectMany(s => s.Pages)
            .Select(p => p.SyncThemeAsync(reloadIfPkuArtToggled))
            .ToList();
        await Task.WhenAll(tasks);
        ActivePage?.ReapplyCornerShaping(force: true);
    }

    private void CollapseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCompactLayout && !_config.SidebarCollapsed)
        {
            _isCompactLayout = false;
            ApplySidebarCollapsed(false);
            return;
        }
        _isCompactLayout = false;
        _config.SidebarCollapsed = !_config.SidebarCollapsed;
        SaveConfigPreservingStartupOverrides();
        ApplySidebarCollapsed(_config.SidebarCollapsed);
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => ActivePage?.GoBack();

    private void ForwardButton_Click(object sender, RoutedEventArgs e) => ActivePage?.GoForward();

    private void ReloadButton_Click(object sender, RoutedEventArgs e) => ActivePage?.Reload();

    private async void AutofillButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ActivePage is not null)
            {
                await ActivePage.TriggerManualAutofillAsync();
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"一键填表失败：{ex.Message}", 5000);
        }
    }

    private async void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _config.Theme = _config.Theme == "dark" ? "light" : "dark";
            _themeStartupOverrideActive = false;
            SaveConfigPreservingStartupOverrides();
            await SyncAllWebThemesAsync(reloadIfPkuArtToggled: false);
        }
        catch (Exception ex)
        {
            ShowStatus($"主题切换失败：{ex.Message}", 5000);
        }
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var prevPkuArt = _config.PkuArtEnabled;
            var prevTheme = _config.Theme;
            var prevDarkSync = _config.WebDarkModeSync;
            var prevBypassProxy = _config.BypassSystemProxy;

            var dialog = new SettingsWindow(
                _config,
                _credStore,
                onClearCookies: async () =>
                {
                    var pages = _lru.AllSessions.SelectMany(s => s.Pages).ToList();
                    var targetPage = ActivePage ?? pages.FirstOrDefault();
                    if (targetPage is null)
                    {
                        ShowStatus("当前尚未打开任何校内网页会话，进入任意站点后可清理 Cookie", 4500);
                        return false;
                    }

                    var cleared = await targetPage.ClearAllCookiesAsync();
                    if (cleared)
                    {
                        foreach (var page in pages)
                        {
                            try { page.Reload(); } catch { }
                        }
                        ShowStatus("已清除全部持久化 Cookie", 4000);
                        return true;
                    }

                    ShowStatus("Cookie 清理未能完成", 4500);
                    return false;
                },
                onClearCache: () =>
                {
                    var currentId = IsHomeActive ? null : _activeModuleId;
                    foreach (var id in _lru.CachedModuleIds.ToList())
                    {
                        if (!string.Equals(id, currentId, StringComparison.OrdinalIgnoreCase))
                        {
                            RemoveModuleVisuals(id);
                            _lru.Remove(id);
                        }
                    }
                    SyncSidebarVisualStates();
                    UpdateCacheBadge();
                    ShowStatus("已释放后台保活页面缓存", 3500);
                })
            {
                Owner = this,
            };

            var confirmed = dialog.ShowDialog() == true;
            if (dialog.CredentialsChanged)
            {
                UpdateCredentialBadge();
                foreach (var p in _lru.AllSessions.SelectMany(s => s.Pages))
                {
                    p.ResetAutofillGuards();
                }
            }

            if (confirmed)
            {
                _themeStartupOverrideActive = false;
                SaveConfigPreservingStartupOverrides();
                _lru.EnforceLimit(_config.MaxCachedModules, evicted => RemoveModuleVisuals(evicted.ModuleId), protectedModuleId: IsHomeActive ? null : _activeModuleId);

                var pkuArtChanged = prevPkuArt != _config.PkuArtEnabled;
                if (pkuArtChanged || prevTheme != _config.Theme || prevDarkSync != _config.WebDarkModeSync)
                {
                    await SyncAllWebThemesAsync(reloadIfPkuArtToggled: pkuArtChanged);
                }

                if (dialog.HomeImageChanged)
                {
                    _homePageView?.ReloadArtwork(_config.CustomHomeImagePath);
                }

                UpdateCredentialBadge();
                UpdateCacheBadge();
                SyncSidebarVisualStates();
                if (prevBypassProxy != _config.BypassSystemProxy)
                {
                    ShowStatus("网络直连/代理设置已保存，请重启 PKU Desktop 生效", 6000);
                }
                else
                {
                    ShowStatus("设置已保存并生效", 3000);
                }
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"设置处理失败：{ex.Message}", 6000);
        }
    }

    private void ManageSitesButton_Click(object sender, RoutedEventArgs e)
    {
        var oldSites = _config.Sites.Select(s => s.Clone()).ToList();
        var dialog = new SitesWindow(_config.Sites, isDark: _config.Theme == "dark") { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _config.Sites = dialog.ResultSites;
            foreach (var oldSite in oldSites)
            {
                var replacement = _config.Sites.FirstOrDefault(s =>
                    string.Equals(s.Id, oldSite.Id, StringComparison.OrdinalIgnoreCase));
                if (replacement is null || !string.Equals(replacement.Url?.Trim(), oldSite.Url?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    RemoveModuleVisuals(oldSite.Id);
                    _lru.Remove(oldSite.Id);
                }
            }

            SaveConfigPreservingStartupOverrides();
            RebuildSidebar();
            ApplySidebarCollapsed(EffectiveSidebarCollapsed);

            var activeStillListed = _activeModuleId is not null
                && _config.Sites.Any(s => string.Equals(s.Id, _activeModuleId, StringComparison.OrdinalIgnoreCase));
            if (!IsHomeActive && (!activeStillListed || _lru.TryGet(_activeModuleId!) is null))
            {
                _ = OpenStartupAfterSiteChangeAsync();
            }

            SyncSidebarVisualStates();
            UpdateCacheBadge();
            ShowStatus("侧边栏站点已更新", 3000);
        }
    }

    private async Task OpenStartupAfterSiteChangeAsync()
    {
        try
        {
            await OpenModuleAsync(ResolveStartupSite(), forceReload: false);
        }
        catch (Exception ex)
        {
            ShowStatus($"切换站点失败：{ex.Message}", 5000);
        }
    }

    private void AddressBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var url = AddressBox.Text.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                ActivePage?.Navigate(url);
            }
            QuickAddressBar.Visibility = Visibility.Collapsed;
            ActivePage?.ReapplyCornerShaping(force: true);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            QuickAddressBar.Visibility = Visibility.Collapsed;
            ActivePage?.ReapplyCornerShaping(force: true);
            e.Handled = true;
        }
    }

    private void HideAddressBarButton_Click(object sender, RoutedEventArgs e)
    {
        QuickAddressBar.Visibility = Visibility.Collapsed;
        ActivePage?.ReapplyCornerShaping(force: true);
    }

    private void OpenExternalButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsHomeActive)
        {
            ShowStatus("当前处于本地纯净主页，无需在外部浏览器打开", 3000);
            return;
        }
        var url = ActivePage?.CurrentUrl;
        if (!string.IsNullOrWhiteSpace(url) && !url.StartsWith("pku://", StringComparison.OrdinalIgnoreCase))
        {
            LaunchExternalUrl(url);
        }
    }

    private void OpenDownloadDirButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_lastDownloadDir) && Directory.Exists(_lastDownloadDir))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _lastDownloadDir,
                UseShellExecute = true,
            });
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        var alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;

        if (ctrl && e.Key == Key.L)
        {
            if (QuickAddressBar.Visibility == Visibility.Visible)
            {
                QuickAddressBar.Visibility = Visibility.Collapsed;
            }
            else
            {
                AddressBox.Text = ActivePage?.CurrentUrl ?? string.Empty;
                QuickAddressBar.Visibility = Visibility.Visible;
                AddressBox.Focus();
                AddressBox.SelectAll();
            }
            ActivePage?.ReapplyCornerShaping(force: true);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && QuickAddressBar.Visibility == Visibility.Visible)
        {
            QuickAddressBar.Visibility = Visibility.Collapsed;
            ActivePage?.ReapplyCornerShaping(force: true);
            e.Handled = true;
            return;
        }

        if ((ctrl && e.Key == Key.R) || e.Key == Key.F5)
        {
            ActivePage?.Reload();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.W && !IsHomeActive && ActiveModuleSession is { Pages.Count: > 1 } session)
        {
            CloseSubTab(session, session.ActiveIndex);
            e.Handled = true;
            return;
        }

        if (alt && e.Key == Key.Left)
        {
            ActivePage?.GoBack();
            e.Handled = true;
            return;
        }

        if (alt && e.Key == Key.Right)
        {
            ActivePage?.GoForward();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D9)
        {
            var idx = e.Key - Key.D1;
            if (idx >= 0 && idx < _config.Sites.Count)
            {
                _ = OpenModuleAsync(_config.Sites[idx], forceReload: false);
                e.Handled = true;
            }
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_forceQuit && _config.MinimizeToTray && _trayIcon is not null)
        {
            e.Cancel = true;
            Hide();
            _trayIcon.ShowBalloonTip(
                2200,
                "PKU Desktop",
                "已最小化到系统托盘，双击图标可随时恢复窗口。",
                System.Windows.Forms.ToolTipIcon.Info);
            return;
        }

        try
        {
            if (WindowState == WindowState.Normal)
            {
                _config.WindowWidth = Width;
                _config.WindowHeight = Height;
            }
            SaveConfigPreservingStartupOverrides();
        }
        finally
        {
            _lru.Dispose();
            if (_trayIcon is not null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _trayMenu?.Dispose();
            _trayMenu = null;
            if (_ownedTrayIcon is not null)
            {
                _ownedTrayIcon.Dispose();
                _ownedTrayIcon = null;
            }
        }
    }

    private static void LaunchExternalUrl(string url)
    {
        var safeUrl = AppConfig.NormalizeHttpUrl(url);
        if (safeUrl is null)
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = safeUrl, UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch failures
        }
    }

    private static string ShortenTitle(string title, int limit = 18)
    {
        var clean = string.IsNullOrWhiteSpace(title) ? "新页面" : title.Trim();
        return clean.Length <= limit ? clean : clean[..(limit - 1)] + "…";
    }
}

file static class SiteItemExtensions
{
    public static string nameOrFallback(this SiteItem site)
        => string.IsNullOrWhiteSpace(site.Name) ? site.Url : site.Name;
}
