using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PKUDesktop.Services;

/// <summary>
/// Win11 / Win10 native DWM window chrome integration (rounded corners, subtle border, immersive dark mode),
/// plus rounded-corner shaping for HWND-hosted content (WebView2) that WPF clipping cannot reach.
/// </summary>
public static class NativeWindowHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ApplyTitleBarTheme(Window window, bool isDark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var darkFlag = isDark ? 1 : 0;
        if (DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref darkFlag, sizeof(int));
        }

        // Request native Windows 11 rounded corners for custom WindowChrome windows
        var cornerPref = DwmwcpRound;
        DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));

        // Match exact frame background color (COLORREF = 0x00BBGGRR)
        // Dark: #0B0C10 -> 0x00100C0B, Light: #F3F4F7 -> 0x00F7F4F3
        var captionColor = isDark ? 0x00100C0B : 0x00F7F4F3;
        DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(int));

        // Subtle outer border matching the Obsidian / Alabaster palette
        // Dark: #242936 -> 0x00362924, Light: #CDD4E0 -> 0x00E0D4CD
        var borderColor = isDark ? 0x00362924 : 0x00E0D4CD;
        DwmSetWindowAttribute(handle, DwmwaBorderColor, ref borderColor, sizeof(int));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out WinRect lpRect);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out WinRect lpRect);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int ellipseWidth, int ellipseHeight);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    public readonly record struct RoundedRegionState(IntPtr Hwnd, int Width, int Height, int RadiusX, int RadiusY);

    /// <summary>
    /// Rounds the corners of HWND-hosted content. WPF Clip has no effect on child windows, so the
    /// region of the host window WPF owns is shaped instead. Chromium's own windows are left alone:
    /// they are recreated and resized behind our back, and a stale region there clips the page.
    /// </summary>
    public static void ApplyRoundedCorners(UIElement element, double radius)
    {
        RoundedRegionState state = default;
        ApplyRoundedCorners(element, radius, ref state);
    }

    public static bool ApplyRoundedCorners(UIElement element, double radius, ref RoundedRegionState lastState)
    {
        if (radius <= 0 || !element.IsVisible)
        {
            return false;
        }

        if (PresentationSource.FromVisual(element) is not HwndSource source)
        {
            return false;
        }

        var hwnd = FindHostedHwnd(source.Handle, element);
        if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var hostRect))
        {
            return false;
        }

        var width = hostRect.Right - hostRect.Left;
        var height = hostRect.Bottom - hostRect.Top;
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        var dpi = VisualTreeHelper.GetDpi(element);
        var radiusPxX = (int)Math.Round(radius * dpi.DpiScaleX);
        var radiusPxY = (int)Math.Round(radius * dpi.DpiScaleY);
        if (radiusPxX <= 0 || radiusPxY <= 0)
        {
            return false;
        }

        var nextState = new RoundedRegionState(hwnd, width, height, radiusPxX, radiusPxY);
        if (nextState == lastState)
        {
            return true;
        }

        if (!ApplyRegion(hwnd, width, height, radiusPxX, radiusPxY))
        {
            return false;
        }

        lastState = nextState;
        return true;
    }

    /// <summary>
    /// Locates the WPF-owned Static host child window created for WebView2, ignoring Chromium's
    /// internal windows (e.g. Chrome_WidgetWin_0/1, Intermediate D3D Window).
    /// </summary>
    private static IntPtr FindHostedHwnd(IntPtr rootHwnd, UIElement element)
    {
        var dpi = VisualTreeHelper.GetDpi(element);
        var origin = element.PointToScreen(new System.Windows.Point(0, 0));
        var width = element.RenderSize.Width * dpi.DpiScaleX;
        var height = element.RenderSize.Height * dpi.DpiScaleY;
        if (width <= 0 || height <= 0)
        {
            return IntPtr.Zero;
        }

        IntPtr match = IntPtr.Zero;
        EnumChildWindows(rootHwnd, (child, _) =>
        {
            if (!IsWindowVisible(child) || GetParent(child) != rootHwnd || !GetWindowRect(child, out var rect))
            {
                return true;
            }

            var className = new System.Text.StringBuilder(64);
            var len = GetClassName(child, className, className.Capacity);
            if (len <= 0 || !string.Equals(className.ToString(), "Static", StringComparison.Ordinal))
            {
                return true;
            }

            if (Math.Abs(rect.Left - origin.X) <= 2
                && Math.Abs(rect.Top - origin.Y) <= 2
                && Math.Abs((rect.Right - rect.Left) - width) <= 2
                && Math.Abs((rect.Bottom - rect.Top) - height) <= 2)
            {
                match = child;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return match;
    }

    private static bool ApplyRegion(IntPtr hwnd, int width, int height, int radiusPxX, int radiusPxY)
    {
        var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, radiusPxX * 2, radiusPxY * 2);
        if (region == IntPtr.Zero)
        {
            return false;
        }

        // SetWindowRgn takes ownership of the region on success.
        if (SetWindowRgn(hwnd, region, true) == 0)
        {
            DeleteObject(region);
            return false;
        }

        return true;
    }
}
