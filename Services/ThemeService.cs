using System.Windows;
using System.Windows.Media;

namespace PKUDesktop.Services;

/// <summary>
/// Dynamic WPF ResourceDictionary palette for the unified Modern Workbench aesthetic:
/// - Dark: Obsidian Graphite (deep neutral slate layers, hairline rims, restrained Yanyuan crimson)
/// - Light: Crisp Alabaster (soft cool-neutral frame with pure floating cards &amp; refined crimson accent)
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
            SetBrush(res, "WindowBgBrush", "#0B0C10");
            SetBrush(res, "SidebarBgBrush", "#0B0C10");
            SetBrush(res, "ContentBgBrush", "#0F1117");
            SetBrush(res, "SurfaceBgBrush", "#12141B");
            SetBrush(res, "SurfaceElevatedBrush", "#171A23");
            SetBrush(res, "SurfaceHoverBrush", "#1E222E");
            SetBrush(res, "InputBgBrush", "#0D0F14");
            SetBrush(res, "BorderSubtleBrush", "#1D212B");
            SetBrush(res, "BorderStrongBrush", "#2B3140");
            SetBrush(res, "BorderHairlineBrush", "#14FFFFFF");
            SetBrush(res, "TextPrimaryBrush", "#F0F2F7");
            SetBrush(res, "TextSecondaryBrush", "#98A1B3");
            SetBrush(res, "TextMutedBrush", "#636B7E");
            SetBrush(res, "NavHoverBgBrush", "#151822");
            SetBrush(res, "NavActiveBgBrush", "#1B1519");
            SetBrush(res, "NavActiveBorderBrush", "#3A1E26");
            SetBrush(res, "NavActiveTextBrush", "#FFFFFF");
            SetBrush(res, "NavActiveIndicatorBrush", "#E11D48");
            SetBrush(res, "AccentBrush", "#C41E3A");
            SetBrush(res, "AccentHoverBrush", "#DC2645");
            SetBrush(res, "AccentSoftBrush", "#271419");
            SetBrush(res, "AccentTextBrush", "#FB7185");
            SetBrush(res, "StatusBarBgBrush", "#0B0C10");
            SetBrush(res, "TabInactiveBgBrush", "#13161E");
            SetBrush(res, "TabActiveBgBrush", "#1B1F2B");
            SetBrush(res, "CacheDotBrush", "#34D399");
            SetBrush(res, "CloseHoverBgBrush", "#E11D48");
            SetBrush(res, "ToggleTrackOffBrush", "#242936");
            SetBrush(res, "ToggleKnobBrush", "#F1F3F7");
        }
        else
        {
            SetBrush(res, "WindowBgBrush", "#F2F4F7");
            SetBrush(res, "SidebarBgBrush", "#F2F4F7");
            SetBrush(res, "ContentBgBrush", "#FFFFFF");
            SetBrush(res, "SurfaceBgBrush", "#E9ECF2");
            SetBrush(res, "SurfaceElevatedBrush", "#FFFFFF");
            SetBrush(res, "SurfaceHoverBrush", "#E2E6EE");
            SetBrush(res, "InputBgBrush", "#FFFFFF");
            SetBrush(res, "BorderSubtleBrush", "#E1E5ED");
            SetBrush(res, "BorderStrongBrush", "#CBD2DF");
            SetBrush(res, "BorderHairlineBrush", "#D9FFFFFF");
            SetBrush(res, "TextPrimaryBrush", "#131722");
            SetBrush(res, "TextSecondaryBrush", "#525B6E");
            SetBrush(res, "TextMutedBrush", "#8993A6");
            SetBrush(res, "NavHoverBgBrush", "#E7EBF2");
            SetBrush(res, "NavActiveBgBrush", "#FFFFFF");
            SetBrush(res, "NavActiveBorderBrush", "#DCE1EB");
            SetBrush(res, "NavActiveTextBrush", "#131722");
            SetBrush(res, "NavActiveIndicatorBrush", "#A61028");
            SetBrush(res, "AccentBrush", "#A61028");
            SetBrush(res, "AccentHoverBrush", "#BE1631");
            SetBrush(res, "AccentSoftBrush", "#FBECEF");
            SetBrush(res, "AccentTextBrush", "#A61028");
            SetBrush(res, "StatusBarBgBrush", "#F2F4F7");
            SetBrush(res, "TabInactiveBgBrush", "#E7EBF2");
            SetBrush(res, "TabActiveBgBrush", "#FFFFFF");
            SetBrush(res, "CacheDotBrush", "#10B981");
            SetBrush(res, "CloseHoverBgBrush", "#E11D48");
            SetBrush(res, "ToggleTrackOffBrush", "#CFD5E1");
            SetBrush(res, "ToggleKnobBrush", "#FFFFFF");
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
