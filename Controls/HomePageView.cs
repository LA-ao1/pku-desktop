using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PKUDesktop.Models;

namespace PKUDesktop.Controls;

/// <summary>
/// Pure native WPF Home page displaying either a user-uploaded image or the built-in
/// Peking University Weiming Lake & Boya Pagoda illustration.
/// Loads zero WebView2 instances, makes zero network requests, and triggers zero logins.
/// Supports right-click menu and direct image drag-and-drop with zero visual clutter.
/// </summary>
public sealed class HomePageView : Grid
{
    public const string ResourceName = "PKUDesktop.Assets.pku_home.jpg";

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp",
    };

    private readonly System.Windows.Controls.Image _image;
    private readonly MenuItem _resetMenuItem;

    public event Action? UploadRequested;
    public event Action? ResetRequested;
    public event Action<string>? ImageFileDropped;

    public HomePageView(string? customImagePath = null)
    {
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        ClipToBounds = true;
        AllowDrop = true;

        _image = new System.Windows.Controls.Image
        {
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SnapsToDevicePixels = true,
        };
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        Children.Add(_image);

        var ctxMenu = new ContextMenu();
        var uploadItem = new MenuItem { Header = "更换主页图片..." };
        uploadItem.Click += (_, _) => UploadRequested?.Invoke();
        _resetMenuItem = new MenuItem { Header = "恢复默认未名湖插画" };
        _resetMenuItem.Click += (_, _) => ResetRequested?.Invoke();
        ctxMenu.Items.Add(uploadItem);
        ctxMenu.Items.Add(_resetMenuItem);
        ContextMenu = ctxMenu;

        DragOver += HomePageView_DragOver;
        Drop += HomePageView_Drop;

        ReloadArtwork(customImagePath);
    }

    public void ReloadArtwork(string? customImagePath)
    {
        var customLoaded = LoadCustomArtwork(customImagePath);
        _image.Source = customLoaded ?? LoadEmbeddedArtwork();
        _resetMenuItem.IsEnabled = customLoaded is not null;
    }

    public static bool IsSupportedImageFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && SupportedExtensions.Contains(ext);
    }

    /// <summary>
    /// Copies a user-selected image into PKUDesktop's local app data directory so moving or
    /// deleting the original file later never breaks the Home page.
    /// </summary>
    public static string ImportCustomImage(string sourcePath, string? targetDir = null)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("找不到所选图片文件。", sourcePath);
        }
        if (!IsSupportedImageFile(sourcePath))
        {
            throw new NotSupportedException("仅支持 PNG / JPG / JPEG / WEBP / BMP 格式的图片。");
        }

        var dir = targetDir ?? AppConfig.GetAppDataDir();
        Directory.CreateDirectory(dir);

        // Validate decodability before saving
        var testBitmap = LoadCustomArtwork(sourcePath);
        if (testBitmap is null)
        {
            throw new InvalidDataException("无法解析该图片文件，请更换其他图片重试。");
        }

        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        var destPath = Path.Combine(dir, $"custom_home_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}");
        File.Copy(sourcePath, destPath, overwrite: true);

        CleanupOldCustomImages(dir, keepPath: destPath);
        return destPath;
    }

    public static void CleanupOldCustomImages(string? targetDir = null, string? keepPath = null)
    {
        try
        {
            var dir = targetDir ?? AppConfig.GetAppDataDir();
            if (!Directory.Exists(dir))
            {
                return;
            }
            foreach (var file in Directory.GetFiles(dir, "custom_home_*"))
            {
                if (!string.IsNullOrEmpty(keepPath)
                    && string.Equals(Path.GetFullPath(file), Path.GetFullPath(keepPath), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                try
                {
                    File.Delete(file);
                }
                catch
                {
                    // Ignore transient cleanup failure
                }
            }
        }
        catch
        {
            // Ignore cleanup failure
        }
    }

    public static BitmapImage? LoadCustomArtwork(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }
        try
        {
            // Load via MemoryStream so the file on disk is never locked
            var bytes = File.ReadAllBytes(filePath);
            using var ms = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 2560;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public static BitmapImage? LoadEmbeddedArtwork()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream(ResourceName);
            if (stream is null)
            {
                return null;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void HomePageView_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (TryGetDroppedImagePath(e.Data, out _))
        {
            e.Effects = System.Windows.DragDropEffects.Copy;
        }
        else
        {
            e.Effects = System.Windows.DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void HomePageView_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (TryGetDroppedImagePath(e.Data, out var path) && path is not null)
        {
            ImageFileDropped?.Invoke(path);
        }
        e.Handled = true;
    }

    private static bool TryGetDroppedImagePath(System.Windows.IDataObject data, out string? imagePath)
    {
        imagePath = null;
        if (!data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            return false;
        }
        if (data.GetData(System.Windows.DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            var candidate = files.FirstOrDefault(IsSupportedImageFile);
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                imagePath = candidate;
                return true;
            }
        }
        return false;
    }
}
