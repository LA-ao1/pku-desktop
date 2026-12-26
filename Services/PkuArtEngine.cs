using System.IO;
using System.Reflection;

namespace PKUDesktop.Services;

/// <summary>
/// Native two-stage PKU-Art engine tailored for PKU Desktop WebView2:
/// - Stage 1 (pku_art_styles.js): Zero-flash DocumentCreated CSS router with O(1) cascade tail
///   ordering, deduplicated stylesheets, streamlined 140ms desktop transitions, and local virtual-host
///   SVG icons (zero external CDN latency).
/// - Stage 2 (pku_art_features.js): Decoupled DOM &amp; download enhancements (course serial cleanup,
///   direct file open, batch download, HLS video download, elective &amp; IAAA refactors) without
///   redundant webpage theme toggle buttons or favicon observers.
/// </summary>
public static class PkuArtEngine
{
    public const string VirtualIconHost = "pku-art-icons.local";
    public const string VirtualIconBaseUrl = "https://pku-art-icons.local/";
    public const string FallbackCdnIconBaseUrl = "https://cdn.arthals.ink/css/src/";

    private const string IconBaseToken = "__PKU_ART_ICON_BASE__";
    private const string InitialDarkToken = "__PKU_ART_INITIAL_DARK__";

    private static readonly HashSet<string> SupportedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "course.pku.edu.cn",
        "elective.pku.edu.cn",
        "iaaa.pku.edu.cn",
        "onlineroomse.pku.edu.cn",
    };

    private static readonly Lazy<string> Stage1Template = new(() => ReadEmbeddedText("PKUDesktop.Assets.pku_art_styles.js"));
    private static readonly Lazy<string> Stage2Script = new(() => ReadEmbeddedText("PKUDesktop.Assets.pku_art_features.js"));

    public static bool IsSupportedHost(string? host)
        => !string.IsNullOrWhiteSpace(host) && SupportedHosts.Contains(host);

    public static bool IsSupportedUrl(string? url)
        => !string.IsNullOrWhiteSpace(url)
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && SupportedHosts.Contains(uri.Host);

    /// <summary>
    /// Locate the localized SVG icon folder deployed beside the executable (or in the working directory).
    /// Returns null when the folder or required assets are unavailable so callers can fall back to CDN.
    /// </summary>
    public static string? ResolveLocalIconDirectory()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Assets", "pku-art-icons"),
            Path.Combine(Directory.GetCurrentDirectory(), "Assets", "pku-art-icons"),
        };

        foreach (var dir in candidates)
        {
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "PKU_Logo.svg")))
            {
                return dir;
            }
        }

        return null;
    }

    public static string BuildStage1StyleEngineScript(bool initialDark, bool useLocalIcons)
    {
        var template = Stage1Template.Value;
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        var iconBase = useLocalIcons ? VirtualIconBaseUrl : FallbackCdnIconBaseUrl;
        var darkFlag = initialDark ? "true" : "false";
        return template
            .Replace(IconBaseToken, iconBase, StringComparison.Ordinal)
            .Replace(InitialDarkToken, darkFlag, StringComparison.Ordinal);
    }

    public static string BuildStage2FeaturesScript() => Stage2Script.Value;

    private static string ReadEmbeddedText(string resourceName)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return string.Empty;
        }
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
