using System.Windows;
using System.Windows.Controls;
using PKUDesktop.Models;
using PKUDesktop.Services;

namespace PKUDesktop.Views;

public partial class SitesWindow : Window
{
    private List<SiteItem> _sites;
    private bool _suppressSelection;

    public List<SiteItem> ResultSites => _sites;

    public SitesWindow(IEnumerable<SiteItem> sites, bool? isDark = null)
    {
        _sites = sites.Select(s => s.Clone()).ToList();
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var dark = isDark ?? (AppConfig.Load().Theme == "dark");
            NativeWindowHelper.ApplyTitleBarTheme(this, dark);
        };
        RefreshList(selectIndex: _sites.Count > 0 ? 0 : -1);
    }

    private void RefreshList(int selectIndex)
    {
        _suppressSelection = true;
        SitesListBox.Items.Clear();
        foreach (var site in _sites)
        {
            SitesListBox.Items.Add($"{site.Icon}   {site.Name}");
        }
        _suppressSelection = false;

        if (selectIndex >= 0 && selectIndex < _sites.Count)
        {
            SitesListBox.SelectedIndex = selectIndex;
            PopulateForm(selectIndex);
        }
        else
        {
            NameBox.Clear();
            UrlBox.Clear();
            IconBox.Clear();
            DescBox.Clear();
        }
    }

    private void SitesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection)
        {
            return;
        }
        var idx = SitesListBox.SelectedIndex;
        if (idx >= 0 && idx < _sites.Count)
        {
            PopulateForm(idx);
        }
    }

    private void PopulateForm(int index)
    {
        var site = _sites[index];
        NameBox.Text = site.Name;
        UrlBox.Text = site.Url;
        IconBox.Text = site.Icon;
        DescBox.Text = site.Description;
    }

    private bool ApplyCurrentEdit()
    {
        var idx = SitesListBox.SelectedIndex;
        if (idx < 0 || idx >= _sites.Count)
        {
            return true;
        }

        var name = NameBox.Text.Trim();
        var url = UrlBox.Text.Trim();
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url))
        {
            System.Windows.MessageBox.Show(this, "站点名称和网址不能为空。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        string? normalizedUrl = url.Equals(AppConfig.NativeHomeUrl, StringComparison.OrdinalIgnoreCase)
            ? AppConfig.NativeHomeUrl
            : AppConfig.NormalizeHttpUrl(url);
        if (normalizedUrl is null)
        {
            System.Windows.MessageBox.Show(
                this,
                "请输入有效的网址（仅支持 http:// 或 https:// 地址）。",
                "网址格式不正确",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
        url = normalizedUrl;

        var site = _sites[idx];
        site.Name = name;
        site.Url = url;
        site.Icon = string.IsNullOrWhiteSpace(IconBox.Text) ? "🔗" : IconBox.Text.Trim();
        site.Description = DescBox.Text.Trim();

        _suppressSelection = true;
        SitesListBox.Items[idx] = $"{site.Icon}   {site.Name}";
        SitesListBox.SelectedIndex = idx;
        _suppressSelection = false;
        return true;
    }

    private void ApplyItemButton_Click(object sender, RoutedEventArgs e) => ApplyCurrentEdit();

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyCurrentEdit())
        {
            return;
        }
        _sites.Add(new SiteItem
        {
            Id = $"custom-{Guid.NewGuid():N}"[..15],
            Name = "自定义站点",
            Url = "https://www.pku.edu.cn/",
            Icon = "🔗",
            Description = string.Empty,
        });
        RefreshList(_sites.Count - 1);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var idx = SitesListBox.SelectedIndex;
        if (idx < 0)
        {
            return;
        }
        if (_sites.Count <= 1)
        {
            System.Windows.MessageBox.Show(this, "至少保留一个侧边栏站点。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _sites.RemoveAt(idx);
        RefreshList(Math.Min(idx, _sites.Count - 1));
    }

    private void MoveUpButton_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);

    private void MoveDownButton_Click(object sender, RoutedEventArgs e) => MoveSelected(1);

    private void MoveSelected(int delta)
    {
        var idx = SitesListBox.SelectedIndex;
        var target = idx + delta;
        if (idx < 0 || target < 0 || target >= _sites.Count)
        {
            return;
        }
        if (!ApplyCurrentEdit())
        {
            return;
        }
        (_sites[idx], _sites[target]) = (_sites[target], _sites[idx]);
        RefreshList(target);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _sites = AppConfig.CreateDefaultSites();
        RefreshList(0);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyCurrentEdit())
        {
            return;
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
