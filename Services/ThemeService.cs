using System.Windows;
using System.Windows.Media;

namespace PKUDesktop.Services;

/// <summary>
/// Dynamic WPF ResourceDictionary palette for the Matte Architectural aesthetic:
/// - Dark: Architectural Ink (pure neutral matte charcoal surfaces, crisp 1px hairlines, dignified Yanyuan crimson)
/// - Light: Architectural Paper (pure white &amp; warm-neutral alabaster surfaces, high-contrast ink, dignified crimson)
/// Zero frosted glass, zero neon tint, zero decorative glow.
/// </summary>
public static class ThemeService
{
    public static void ApplyTheme(string theme)
    {
        var isDark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
        var res = System.Windows.Application.Current.Resources;

        if (isDark)
        {
            SetBrush(res, "WindowBgBrush", "#141414");
            SetBrush(res, "SidebarBgBrush", "#141414");
            SetBrush(res, "ContentBgBrush", "#191919");
            SetBrush(res, "SurfaceBgBrush", "#1C1C1C");
            SetBrush(res, "SurfaceElevatedBrush", "#1F1F1F");
            SetBrush(res, "SurfaceHoverBrush", "#262626");
            SetBrush(res, "InputBgBrush", "#141414");
            SetBrush(res, "BorderSubtleBrush", "#262626");
            SetBrush(res, "BorderStrongBrush", "#363636");
            SetBrush(res, "BorderHairlineBrush", "#262626");
            SetBrush(res, "TextPrimaryBrush", "#F2F2F2");
            SetBrush(res, "TextSecondaryBrush", "#A3A3A3");
            SetBrush(res, "TextMutedBrush", "#707070");
            SetBrush(res, "NavHoverBgBrush", "#1E1E1E");
            SetBrush(res, "NavActiveBgBrush", "#232323");
            SetBrush(res, "NavActiveBorderBrush", "#232323");
            SetBrush(res, "NavActiveTextBrush", "#FFFFFF");
            SetBrush(res, "NavActiveIndicatorBrush", "#B81D33");
            SetBrush(res, "AccentBrush", "#A8162B");
            SetBrush(res, "AccentHoverBrush", "#BE1D35");
            SetBrush(res, "AccentSoftBrush", "#26181A");
            SetBrush(res, "AccentTextBrush", "#E06C7D");
            SetBrush(res, "StatusBarBgBrush", "#141414");
            SetBrush(res, "TabInactiveBgBrush", "#141414");
            SetBrush(res, "TabActiveBgBrush", "#1F1F1F");
            SetBrush(res, "CacheDotBrush", "#52A87A");
            SetBrush(res, "CloseHoverBgBrush", "#C42B1C");
            SetBrush(res, "ToggleTrackOffBrush", "#303030");
            SetBrush(res, "ToggleKnobBrush", "#F2F2F2");
        }
        else
        {
            SetBrush(res, "WindowBgBrush", "#FAFAFA");
            SetBrush(res, "SidebarBgBrush", "#FAFAFA");
            SetBrush(res, "ContentBgBrush", "#FFFFFF");
            SetBrush(res, "SurfaceBgBrush", "#F2F2F2");
            SetBrush(res, "SurfaceElevatedBrush", "#FFFFFF");
            SetBrush(res, "SurfaceHoverBrush", "#EBEBEB");
            SetBrush(res, "InputBgBrush", "#FFFFFF");
            SetBrush(res, "BorderSubtleBrush", "#E5E5E5");
            SetBrush(res, "BorderStrongBrush", "#D0D0D0");
            SetBrush(res, "BorderHairlineBrush", "#E5E5E5");
            SetBrush(res, "TextPrimaryBrush", "#141414");
            SetBrush(res, "TextSecondaryBrush", "#595959");
            SetBrush(res, "TextMutedBrush", "#8C8C8C");
            SetBrush(res, "NavHoverBgBrush", "#F0F0F0");
            SetBrush(res, "NavActiveBgBrush", "#EDEDED");
            SetBrush(res, "NavActiveBorderBrush", "#EDEDED");
            SetBrush(res, "NavActiveTextBrush", "#111111");
            SetBrush(res, "NavActiveIndicatorBrush", "#8F001A");
            SetBrush(res, "AccentBrush", "#8F001A");
            SetBrush(res, "AccentHoverBrush", "#A80E2A");
            SetBrush(res, "AccentSoftBrush", "#F7EBED");
            SetBrush(res, "AccentTextBrush", "#8F001A");
            SetBrush(res, "StatusBarBgBrush", "#FAFAFA");
            SetBrush(res, "TabInactiveBgBrush", "#F5F5F5");
            SetBrush(res, "TabActiveBgBrush", "#FFFFFF");
            SetBrush(res, "CacheDotBrush", "#2E8B57");
            SetBrush(res, "CloseHoverBgBrush", "#C42B1C");
            SetBrush(res, "ToggleTrackOffBrush", "#D4D4D4");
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
