using System.Windows;
using System.Windows.Media;

namespace PKUDesktop.Services;

/// <summary>
/// Dynamic WPF ResourceDictionary palette for refined PKU Red Light and Charcoal Dark themes.
/// Every brush is bound via DynamicResource so toggling themes updates the entire app instantly.
/// </summary>
public static class ThemeService
{
    public static void ApplyTheme(string theme)
    {
        var isDark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
        var res = System.Windows.Application.Current.Resources;

        if (isDark)
        {
            SetBrush(res, "WindowBgBrush", "#0D0F12");
            SetBrush(res, "SidebarBgBrush", "#0E1014");
            SetBrush(res, "SurfaceBgBrush", "#15181E");
            SetBrush(res, "SurfaceElevatedBrush", "#1B1F27");
            SetBrush(res, "InputBgBrush", "#0A0C0F");
            SetBrush(res, "BorderSubtleBrush", "#20242C");
            SetBrush(res, "BorderStrongBrush", "#2D333E");
            SetBrush(res, "TextPrimaryBrush", "#ECEEF2");
            SetBrush(res, "TextSecondaryBrush", "#A3AAB8");
            SetBrush(res, "TextMutedBrush", "#7D8596");
            SetBrush(res, "NavHoverBgBrush", "#191C23");
            SetBrush(res, "NavActiveBgBrush", "#261217");
            SetBrush(res, "NavActiveTextBrush", "#FFFFFF");
            SetBrush(res, "NavActiveIndicatorBrush", "#E5394D");
            SetBrush(res, "AccentBrush", "#A81326");
            SetBrush(res, "AccentHoverBrush", "#C21C32");
            SetBrush(res, "AccentSoftBrush", "#2D1419");
            SetBrush(res, "StatusBarBgBrush", "#0B0D10");
            SetBrush(res, "TabInactiveBgBrush", "#15181E");
            SetBrush(res, "TabActiveBgBrush", "#0D0F12");
            SetBrush(res, "CacheDotBrush", "#34D399");
        }
        else
        {
            SetBrush(res, "WindowBgBrush", "#F5F6F8");
            SetBrush(res, "SidebarBgBrush", "#FFFFFF");
            SetBrush(res, "SurfaceBgBrush", "#F7F8FA");
            SetBrush(res, "SurfaceElevatedBrush", "#FFFFFF");
            SetBrush(res, "InputBgBrush", "#F3F4F6");
            SetBrush(res, "BorderSubtleBrush", "#E6E8ED");
            SetBrush(res, "BorderStrongBrush", "#D1D5DE");
            SetBrush(res, "TextPrimaryBrush", "#181B20");
            SetBrush(res, "TextSecondaryBrush", "#5A6270");
            SetBrush(res, "TextMutedBrush", "#9BA3B0");
            SetBrush(res, "NavHoverBgBrush", "#F4F5F8");
            SetBrush(res, "NavActiveBgBrush", "#FDF0F2");
            SetBrush(res, "NavActiveTextBrush", "#8B0012");
            SetBrush(res, "NavActiveIndicatorBrush", "#8B0012");
            SetBrush(res, "AccentBrush", "#8B0012");
            SetBrush(res, "AccentHoverBrush", "#A51529");
            SetBrush(res, "AccentSoftBrush", "#F9E5E8");
            SetBrush(res, "StatusBarBgBrush", "#FFFFFF");
            SetBrush(res, "TabInactiveBgBrush", "#ECEEF2");
            SetBrush(res, "TabActiveBgBrush", "#FFFFFF");
            SetBrush(res, "CacheDotBrush", "#10B981");
        }
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
