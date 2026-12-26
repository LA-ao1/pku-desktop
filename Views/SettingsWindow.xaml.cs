using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PKUDesktop.Controls;
using PKUDesktop.Models;
using PKUDesktop.Services;

namespace PKUDesktop.Views;

public partial class SettingsWindow : Window
{
    private readonly AppConfig _config;
    private readonly CredentialStore _credStore;
    private readonly Func<Task<bool>> _onClearCookies;
    private readonly Action _onClearCache;

    public bool CredentialsChanged { get; private set; }
    public bool HomeImageChanged { get; private set; }
    private string _pendingHomeImagePath = string.Empty;
    private string? _stagedSourceImagePath;
    private bool _pendingResetHomeImage;

    public SettingsWindow(
        AppConfig config,
        CredentialStore credStore,
        Func<Task<bool>> onClearCookies,
        Action onClearCache)
    {
        _config = config;
        _credStore = credStore;
        _onClearCookies = onClearCookies;
        _onClearCache = onClearCache;

        InitializeComponent();
        SourceInitialized += (_, _) => NativeWindowHelper.ApplyTitleBarTheme(this, _config.Theme == "dark");
        LoadValues();
    }

    private void LoadValues()
    {
        var creds = _credStore.Load();
        if (creds is not null)
        {
            UsernameBox.Text = creds.Username;
            PasswordBox.Password = creds.Password;
            CredStatusText.Text = "状态：已安全保存凭据（兼容 Windows 凭据管理器，不落明文文件）。";
            CredStatusText.Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#22C55E"));
        }
        else
        {
            CredStatusText.Text = "状态：尚未保存凭据，当前仅保留持久化浏览器 Cookie 登录态。";
            CredStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        }

        AutoLoginCheck.IsChecked = _config.AutoLoginEnabled;
        AutoSubmitCheck.IsChecked = _config.AutoSubmitEnabled;
        AutoSubmitCheck.IsEnabled = _config.AutoLoginEnabled;
        PkuArtCheck.IsChecked = _config.PkuArtEnabled;
        WebDarkSyncCheck.IsChecked = _config.WebDarkModeSync;
        BypassProxyCheck.IsChecked = _config.BypassSystemProxy;
        TrayCheck.IsChecked = _config.MinimizeToTray;

        SelectComboByTag(ThemeCombo, _config.Theme);
        SelectComboByTag(CacheLimitCombo, _config.MaxCachedModules.ToString());

        StartupSiteCombo.Items.Clear();
        foreach (var site in _config.Sites)
        {
            StartupSiteCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{site.Icon}  {site.Name}",
                Tag = site.Id,
            });
        }
        SelectComboByTag(StartupSiteCombo, _config.StartupSiteId);

        _pendingHomeImagePath = _config.CustomHomeImagePath ?? string.Empty;
        UpdateHomeImageStatus();
    }

    private void UpdateHomeImageStatus()
    {
        var hasCustom = !string.IsNullOrWhiteSpace(_pendingHomeImagePath) && File.Exists(_pendingHomeImagePath);
        HomeImageStatusText.Text = hasCustom ? "已使用自定义图片" : "默认未名湖插画";
        ResetHomeImageButton.IsEnabled = hasCustom;
    }

    private void UploadHomeImageButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择主页背景图片",
            Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        if (HomePageView.LoadCustomArtwork(dialog.FileName) is null)
        {
            System.Windows.MessageBox.Show(this, "无法解析该图片文件，请更换其他图片重试。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _stagedSourceImagePath = dialog.FileName;
        _pendingResetHomeImage = false;
        _pendingHomeImagePath = dialog.FileName;
        HomeImageStatusText.Text = "已选择自定义图片（点击保存后生效）";
        ResetHomeImageButton.IsEnabled = true;
    }

    private void ResetHomeImageButton_Click(object sender, RoutedEventArgs e)
    {
        _stagedSourceImagePath = null;
        _pendingResetHomeImage = true;
        _pendingHomeImagePath = string.Empty;
        HomeImageStatusText.Text = "默认未名湖插画（点击保存后生效）";
        ResetHomeImageButton.IsEnabled = false;
    }

    private static void SelectComboByTag(System.Windows.Controls.ComboBox combo, string tag)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item && string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
    }

    private void AutoLoginCheck_Changed(object sender, RoutedEventArgs e)
    {
        AutoSubmitCheck.IsEnabled = AutoLoginCheck.IsChecked == true;
    }

    private void SaveCredButton_Click(object sender, RoutedEventArgs e)
    {
        var user = UsernameBox.Text.Trim();
        var pass = PasswordBox.Password;
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
        {
            System.Windows.MessageBox.Show(this, "请完整输入学号/账号和密码。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _credStore.Save(user, pass);
            CredentialsChanged = true;
            CredStatusText.Text = "状态：已成功加密写入 Windows 凭据管理器。";
            CredStatusText.Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#22C55E"));
            System.Windows.MessageBox.Show(this, "IAAA 账号与密码已安全保存到系统凭据管理器。", "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"写入凭据失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ClearCredButton_Click(object sender, RoutedEventArgs e)
    {
        _credStore.Clear();
        UsernameBox.Clear();
        PasswordBox.Clear();
        CredentialsChanged = true;
        CredStatusText.Text = "状态：已清除本地系统凭据。";
        CredStatusText.Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F59E0B"));
    }

    private void ClearCacheButton_Click(object sender, RoutedEventArgs e)
    {
        _onClearCache();
        System.Windows.MessageBox.Show(this, "已释放所有后台保活页面缓存。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void ClearCookiesButton_Click(object sender, RoutedEventArgs e)
    {
        var reply = System.Windows.MessageBox.Show(
            this,
            "将清除所有已登录校内网站的持久化 Cookie（不影响已保存的凭据），确定继续吗？",
            "确认清理会话",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (reply == MessageBoxResult.Yes)
        {
            try
            {
                var cleared = await _onClearCookies();
                if (cleared)
                {
                    System.Windows.MessageBox.Show(this, "已清除全部持久化 Cookie。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    System.Windows.MessageBox.Show(
                        this,
                        "当前没有已打开的网页会话（或清理未能执行），未清除 Cookie。请先打开任意校内网站后再试。",
                        "未执行清理",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, $"清理 Cookie 时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var user = UsernameBox.Text.Trim();
        var pass = PasswordBox.Password;
        var existing = _credStore.Load();
        if (!string.IsNullOrEmpty(user) && !string.IsNullOrEmpty(pass)
            && (existing is null || existing.Username != user || existing.Password != pass))
        {
            try
            {
                _credStore.Save(user, pass);
                CredentialsChanged = true;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, $"凭据写入失败：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        string newHomeImagePath = _config.CustomHomeImagePath;
        try
        {
            if (_pendingResetHomeImage)
            {
                HomePageView.CleanupOldCustomImages();
                newHomeImagePath = string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(_stagedSourceImagePath))
            {
                newHomeImagePath = HomePageView.ImportCustomImage(_stagedSourceImagePath);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"主页图片保存失败：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!string.Equals(newHomeImagePath, _config.CustomHomeImagePath, StringComparison.OrdinalIgnoreCase))
        {
            _config.CustomHomeImagePath = newHomeImagePath;
            HomeImageChanged = true;
        }

        _config.AutoLoginEnabled = AutoLoginCheck.IsChecked == true;
        _config.AutoSubmitEnabled = AutoSubmitCheck.IsChecked == true;
        _config.PkuArtEnabled = PkuArtCheck.IsChecked == true;
        _config.WebDarkModeSync = WebDarkSyncCheck.IsChecked == true;
        _config.BypassSystemProxy = BypassProxyCheck.IsChecked == true;
        _config.MinimizeToTray = TrayCheck.IsChecked == true;

        if (ThemeCombo.SelectedItem is ComboBoxItem themeItem && themeItem.Tag is string themeTag)
        {
            _config.Theme = themeTag;
        }
        if (StartupSiteCombo.SelectedItem is ComboBoxItem siteItem && siteItem.Tag is string siteId)
        {
            _config.StartupSiteId = siteId;
        }
        if (CacheLimitCombo.SelectedItem is ComboBoxItem cacheItem && int.TryParse(cacheItem.Tag?.ToString(), out var limit))
        {
            _config.MaxCachedModules = Math.Clamp(limit, 1, 5);
        }

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
