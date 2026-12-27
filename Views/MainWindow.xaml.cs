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
    private const string MaximizeGeometry = "M1.5 1.5 H10.5 V10.5 H1.5 Z";
    private const string RestoreGeometry = "M3.5 1.5 H10.5 V8.5 M1.5 3.5 H8.5 V10.5 H1.5 Z";
    private const string SunIconGeometry = "M10 6 A4 4 0 1 0 10 14 A4 4 0 1 0 10 6 Z M10 2 V3.5 M10 16.5 V18 M2 10 H3.5 M16.5 10 H18 M4.3 4.3 L5.4 5.4 M14.6 14.6 L15.7 15.7 M15.7 4.3 L14.6 5.4 M5.4 14.6 L4.3 15.7";
    private const string MoonIconGeometry = "M15.8 11.8 A6.2 6.2 0 1 1 8.2 4.2 A5.1 5.1 0 0 0 15.8 11.8 Z";

    private static readonly Dictionary<string, string> BuiltInSiteIconGeometries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["home"] = "M3 9.5 L10 3.5 L17 9.5 V16.2 C17 16.64 16.64 17 16.2 17 H12.2 V12.5 H7.8 V17 H3.8 C3.36 17 3 16.64 3 16.2 Z",
        ["portal"] = "M3 8.5 L10 3.5 L17 8.5 M4.5 8.5 V15.5 M8.2 8.5 V15.5 M11.8 8.5 V15.5 M15.5 8.5 V15.5 M3 16.5 H17",
        ["course"] = "M3.5 5 C3.5 4.17 4.17 3.5 5 3.5 H9.5 C10.33 3.5 11 4.17 11 5 V16.5 C10.2 15.8 9.2 15.5 8 15.5 H3.5 Z M16.5 5 C16.5 4.17 15.83 3.5 15 3.5 H11 C10.45 3.5 10 3.95 10 4.5 V16.5 C10.8 15.8 11.8 15.5 13 15.5 H16.5 Z",
        ["yxt"] = "M2.5 8 L10 4 L17.5 8 L10 12 Z M5.5 9.6 V14 C5.5 15.2 7.5 16.3 10 16.3 C12.5 16.3 14.5 15.2 14.5 14 V9.6 M17.5 8 V13.2",
        ["practice"] = "M10 2.5 A7.5 7.5 0 1 0 10 17.5 A7.5 7.5 0 1 0 10 2.5 Z M13.2 6.8 L11.4 11.4 L6.8 13.2 L8.6 8.6 Z",
        ["disk"] = "M5.5 15.5 H14.5 A3.5 3.5 0 0 0 15.1 8.6 A5 5 0 0 0 5.4 7.4 A3.8 3.8 0 0 0 5.5 15.5 Z",
        ["mail"] = "M3 5.5 C3 4.67 3.67 4 4.5 4 H15.5 C16.33 4 17 4.67 17 5.5 V14.5 C17 15.33 16.33 16 15.5 16 H4.5 C3.67 16 3 15.33 3 14.5 Z M3.5 5.2 L10 10.5 L16.5 5.2",
        ["its"] = "M10 2.5 A7.5 7.5 0 1 0 10 17.5 A7.5 7.5 0 1 0 10 2.5 Z M2.7 10 H17.3 M10 2.5 C12.3 4.7 13.5 7.2 13.5 10 C13.5 12.8 12.3 15.3 10 17.5 C7.7 15.3 6.5 12.8 6.5 10 C6.5 7.2 7.7 4.7 10 2.5 Z",
        ["elective"] = "M4 5 H16 C16.83 5 17.5 5.67 17.5 6.5 V15.5 C17.5 16.33 16.83 17 16 17 H4 C3.17 17 2.5 16.33 2.5 15.5 V6.5 C2.5 5.67 3.17 5 4 5 Z M6.5 3 V6.5 M13.5 3 V6.5 M2.5 9 H17.5 M6.5 12.5 H8.5 M11.5 12.5 H13.5",
        ["library"] = "M4 4 H7.5 V16 H4 Z M7.5 4 H11 V16 H7.5 Z M11.6 4.4 L15 3.6 L17.6 15.4 L14.2 16.2 Z",
        ["treehole"] = "M4 5.2 C4 4.26 4.76 3.5 5.7 3.5 H14.3 C15.24 3.5 16 4.26 16 5.2 V11.8 C16 12.74 15.24 13.5 14.3 13.5 H8.5 L5 16.5 V13.5 H5.7 C4.76 13.5 4 12.74 4 11.8 Z M7.5 8.5 H12.5",
    };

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
        UIElement IconElement,
        System.Windows.Shapes.Path? VectorIcon,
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
            StatusToastPill.Visibility = Visibility.Collapsed;
            StatusText.Text = "就绪";
        };

        SourceInitialized += (_, _) => ApplyNativeTitleBarTheme();
        StateChanged += (_, _) =>
        {
            SyncWindowChromeState();
            ActivePage?.ReapplyCornerShaping(force: true);
        };
        DpiChanged += (_, _) => ActivePage?.ReapplyCornerShaping(force: true);
        SizeChanged += MainWindow_SizeChanged;
        Loaded += MainWindow_Loaded;
    }

    private void SyncWindowChromeState()
    {
        var maximized = WindowState == WindowState.Maximized;
        RootChromeGrid.Margin = maximized ? new Thickness(7) : new Thickness(0);
        MaximizeIconPath.Data = Geometry.Parse(maximized ? RestoreGeometry : MaximizeGeometry);
        MaximizeButton.ToolTip = maximized ? "向下还原" : "最大化";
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
            SyncWindowChromeState();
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
            Height = 16,
            CornerRadius = new CornerRadius(1.5),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 0),
            Visibility = Visibility.Hidden,
        };
        indicator.SetResourceReference(Border.BackgroundProperty, "NavActiveIndicatorBrush");

        UIElement iconElement;
        System.Windows.Shapes.Path? vectorIcon = null;
        if (BuiltInSiteIconGeometries.TryGetValue(site.Id, out var geomData))
        {
            vectorIcon = new System.Windows.Shapes.Path
            {
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
                Data = Geometry.Parse(geomData),
                StrokeThickness = 1.55,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            vectorIcon.SetResourceReference(Shape.StrokeProperty, "TextSecondaryBrush");
            iconElement = new Grid
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(8, 0, 0, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { vectorIcon },
            };
        }
        else
        {
            iconElement = new TextBlock
            {
                Text = site.Icon,
                Width = 22,
                FontSize = 14.5,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        var titleText = new TextBlock
        {
            Text = site.Name,
            FontSize = 13.5,
            Margin = new Thickness(9, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var cacheDot = new Ellipse
        {
            Width = 5.5,
            Height = 5.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0),
            Visibility = Visibility.Collapsed,
            ToolTip = "已保活于内存，点击 0ms 瞬切",
        };
        cacheDot.SetResourceReference(Shape.FillProperty, "CacheDotBrush");

        var rowGrid = new Grid();
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(iconElement, 0);
        Grid.SetColumn(titleText, 1);
        Grid.SetColumn(cacheDot, 2);

        rowGrid.Children.Add(iconElement);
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
            Height = 36,
            Margin = new Thickness(0, 1.5, 0, 1.5),
            Padding = new Thickness(6, 0, 6, 0),
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(1),
            BorderBrush = System.Windows.Media.Brushes.Transparent,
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

        return new NavItemVisual(btn, indicator, iconElement, vectorIcon, titleText, cacheDot);
    }

    private static ControlTemplate BuildSidebarNavButtonTemplate()
    {
        var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border), "Bd");
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        borderFactory.SetValue(Border.BorderBrushProperty, System.Windows.Media.Brushes.Transparent);
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        borderFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Stretch);
        contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavHoverBgBrush")) { TargetName = "Bd" });
        hoverTrigger.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, new DynamicResourceExtension("TextPrimaryBrush")));

        var activeMulti = new MultiTrigger();
        activeMulti.Conditions.Add(new Condition(FrameworkElement.TagProperty, "Active"));
        activeMulti.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavActiveBgBrush")) { TargetName = "Bd" });
        activeMulti.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("NavActiveBorderBrush")) { TargetName = "Bd" });
        activeMulti.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, new DynamicResourceExtension("NavActiveTextBrush")));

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
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("SurfaceHoverBrush")) { TargetName = "CloseBd" });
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
        ExitAddressEditMode();
        AddressBox.Text = AppConfig.NativeHomeUrl;
        SyncSidebarVisualStates();
        SyncNavControls();
        UpdateCacheBadge();
    }

    private void EnterAddressEditMode()
    {
        if (IsHomeActive)
        {
            ShowStatus("当前位于本地主页，切换到站点后可按 Ctrl+L 输入网址", 3000);
            return;
        }
        AddressBox.Text = ActivePage?.CurrentUrl ?? string.Empty;
        AddressCapsule.Visibility = Visibility.Visible;
        AddressBox.Focus();
        AddressBox.SelectAll();
    }

    private void ExitAddressEditMode()
    {
        AddressCapsule.Visibility = Visibility.Collapsed;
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
                if (AddressCapsule.Visibility != Visibility.Visible)
                {
                    AddressBox.Text = url;
                }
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
                if (!isLoading && StatusText.Text.StartsWith("正在连接 ", StringComparison.Ordinal))
                {
                    _statusResetTimer.Stop();
                    StatusToastPill.Visibility = Visibility.Collapsed;
                    StatusText.Text = "就绪";
                }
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
        ExitAddressEditMode();
        AddressBox.Text = targetPage?.CurrentUrl ?? string.Empty;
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
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 4, 6, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                BorderThickness = new Thickness(1),
            };
            pill.SetResourceReference(Border.BackgroundProperty, isSelected ? "TabActiveBgBrush" : "TabInactiveBgBrush");
            pill.SetResourceReference(Border.BorderBrushProperty, isSelected ? "BorderStrongBrush" : "BorderSubtleBrush");

            var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            if (isSelected)
            {
                var dot = new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                dot.SetResourceReference(Shape.FillProperty, "NavActiveIndicatorBrush");
                row.Children.Add(dot);
            }

            var label = new TextBlock
            {
                Text = ShortenTitle(page.CurrentTitle),
                FontSize = 12.5,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 210,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, isSelected ? "TextPrimaryBrush" : "TextSecondaryBrush");

            var closeBtn = new System.Windows.Controls.Button
            {
                Content = "✕",
                FontSize = 10.5,
                Width = 18,
                Height = 18,
                Margin = new Thickness(6, 0, 0, 0),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "关闭此子标签页 (Ctrl+W)",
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
        if (index < 0 || index >= session.Pages.Count || session.Pages.Count <= 1)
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
            if (visual.VectorIcon is not null)
            {
                visual.VectorIcon.SetResourceReference(
                    Shape.StrokeProperty,
                    isActive ? "NavActiveIndicatorBrush" : "TextSecondaryBrush");
            }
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
        var width = collapsed ? 64 : 232;
        SidebarColumn.Width = new GridLength(width);
        TopbarBrandColumn.Width = new GridLength(width);
        BrandHeaderGrid.Margin = collapsed ? new Thickness(8, 0, 8, 0) : new Thickness(14, 0, 10, 0);
        SidebarInnerGrid.Margin = collapsed ? new Thickness(8, 2, 8, 10) : new Thickness(10, 2, 10, 10);

        BrandBadge.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        BrandTextPanel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        WorkspaceSectionLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;

        Grid.SetColumn(CollapseButton, collapsed ? 0 : 2);
        Grid.SetColumnSpan(CollapseButton, collapsed ? 3 : 1);
        CollapseButton.HorizontalAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Right;

        foreach (var visual in _navVisuals.Values)
        {
            visual.TitleText.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            visual.Button.Padding = collapsed ? new Thickness(0) : new Thickness(6, 0, 6, 0);
            if (visual.IconElement is FrameworkElement fe)
            {
                Grid.SetColumnSpan(fe, collapsed ? 3 : 1);
                fe.Margin = collapsed ? new Thickness(0) : new Thickness(8, 0, 0, 0);
                fe.HorizontalAlignment = collapsed
                    ? System.Windows.HorizontalAlignment.Center
                    : System.Windows.HorizontalAlignment.Left;
            }
        }

        ManageSitesLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        ManageSitesButton.HorizontalContentAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;
        ManageSitesButton.Padding = collapsed ? new Thickness(0, 7, 0, 7) : new Thickness(9, 7, 9, 7);

        SettingsLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        SettingsButton.HorizontalContentAlignment = collapsed
            ? System.Windows.HorizontalAlignment.Center
            : System.Windows.HorizontalAlignment.Left;
        SettingsButton.Padding = collapsed ? new Thickness(0, 7, 0, 7) : new Thickness(9, 7, 9, 7);

        // Adjust icon right margins when collapsed
        if (ManageSitesButton.Content is StackPanel manageSp && manageSp.Children[0] is FrameworkElement manageIcon)
        {
            manageIcon.Margin = collapsed ? new Thickness(0) : new Thickness(2, 0, 10, 0);
        }
        if (SettingsButton.Content is StackPanel settingsSp && settingsSp.Children[0] is FrameworkElement settingsIcon)
        {
            settingsIcon.Margin = collapsed ? new Thickness(0) : new Thickness(2, 0, 10, 0);
        }

        if (collapsed)
        {
            ThemeBtnCol.Width = new GridLength(0);
            Grid.SetRow(ThemeButton, 1);
            Grid.SetColumn(ThemeButton, 0);
            ThemeButton.Margin = new Thickness(0, 4, 0, 0);
            ThemeButton.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
        }
        else
        {
            ThemeBtnCol.Width = GridLength.Auto;
            Grid.SetRow(ThemeButton, 0);
            Grid.SetColumn(ThemeButton, 1);
            ThemeButton.Margin = new Thickness(4, 0, 0, 0);
            ThemeButton.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        }

        UpdateThemeButtonLabel();
        SyncSidebarVisualStates();
        ActivePage?.ReapplyCornerShaping(force: true);
    }

    private void UpdateThemeButtonLabel()
    {
        var isDark = _config.Theme == "dark";
        ThemeIconPath.Data = Geometry.Parse(isDark ? SunIconGeometry : MoonIconGeometry);
        ThemeButton.ToolTip = isDark ? "切换到浅色模式（晨曦素绢）" : "切换到深色模式（曜石深空）";
    }

    private void UpdateCredentialBadge()
    {
        if (_credStore.HasCredentials())
        {
            var mode = _config.AutoLoginEnabled
                ? (_config.AutoSubmitEnabled ? "自动登录" : "自动填表")
                : "手动填表";
            CredentialBadgeText.Text = mode;
            CredentialDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#22C55E"));
        }
        else
        {
            CredentialBadgeText.Text = "未设凭据";
            CredentialDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F59E0B"));
        }
        UpdateSystemBadgeTooltip();
    }

    private void UpdateCacheBadge()
    {
        CacheBadgeText.Text = $"{_lru.CachedCount}/{_config.MaxCachedModules}";
        UpdateSystemBadgeTooltip();
    }

    private void UpdateSystemBadgeTooltip()
    {
        var netMode = _config.BypassSystemProxy ? "校园直连（绕过系统代理）" : "跟随系统代理";
        var credSummary = _credStore.HasCredentials() ? "已加密保存 IAAA 凭据" : "未保存 IAAA 凭据（点击前往设置）";
        SystemBadgeButton.ToolTip = $"网络：{netMode}\n瞬切缓存：{_lru.CachedCount}/{_config.MaxCachedModules} 个保活模块\n凭据：{credSummary}";
    }

    private void ShowStatus(string message, int durationMs = 4000)
    {
        if (string.IsNullOrWhiteSpace(message) || message == "就绪")
        {
            StatusToastPill.Visibility = Visibility.Collapsed;
            return;
        }
        StatusText.Text = message;
        StatusToastPill.Visibility = Visibility.Visible;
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

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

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
            ExitAddressEditMode();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ExitAddressEditMode();
            e.Handled = true;
        }
    }

    private void AddressBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (AddressCapsule.Visibility == Visibility.Visible)
        {
            ExitAddressEditMode();
        }
    }

    private void HideAddressBarButton_Click(object sender, RoutedEventArgs e) => ExitAddressEditMode();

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
            if (AddressCapsule.Visibility == Visibility.Visible)
            {
                ExitAddressEditMode();
            }
            else
            {
                EnterAddressEditMode();
            }
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && AddressCapsule.Visibility == Visibility.Visible)
        {
            ExitAddressEditMode();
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
