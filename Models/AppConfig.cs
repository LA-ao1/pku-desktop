using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PKUDesktop.Models;

public sealed class SiteItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = "🔗";

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsNativeHome =>
        string.Equals(Id, AppConfig.HomeSiteId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(Url?.Trim(), AppConfig.NativeHomeUrl, StringComparison.OrdinalIgnoreCase);

    public SiteItem Clone() => new()
    {
        Id = Id,
        Name = Name,
        Url = Url,
        Icon = Icon,
        Description = Description,
    };
}

public sealed class AppConfig
{
    public const int CurrentConfigVersion = 4;
    public const string HomeSiteId = "home";
    public const string NativeHomeUrl = "pku://home";
    public const string PortalBizCenterUrl = "https://portal.pku.edu.cn/portal2017/#/bizCenter";

    private static readonly HashSet<string> LegacyPortalUrls = new(StringComparer.OrdinalIgnoreCase)
    {
        "https://portal.pku.edu.cn",
        "https://portal.pku.edu.cn/",
        "http://portal.pku.edu.cn",
        "http://portal.pku.edu.cn/",
        "https://portal.pku.edu.cn/portal2017",
        "https://portal.pku.edu.cn/portal2017/",
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    [JsonPropertyName("sites")]
    public List<SiteItem> Sites { get; set; } = CreateDefaultSites();

    [JsonPropertyName("auto_login_enabled")]
    public bool AutoLoginEnabled { get; set; } = true;

    [JsonPropertyName("auto_submit_enabled")]
    public bool AutoSubmitEnabled { get; set; } = false;

    [JsonPropertyName("minimize_to_tray")]
    public bool MinimizeToTray { get; set; }

    [JsonPropertyName("pku_art_enabled")]
    public bool PkuArtEnabled { get; set; } = true;

    [JsonPropertyName("web_dark_mode_sync")]
    public bool WebDarkModeSync { get; set; } = true;

    [JsonPropertyName("bypass_system_proxy")]
    public bool BypassSystemProxy { get; set; } = true;

    [JsonPropertyName("max_cached_modules")]
    public int MaxCachedModules { get; set; } = 3;

    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "dark";

    [JsonPropertyName("sidebar_collapsed")]
    public bool SidebarCollapsed { get; set; }

    [JsonPropertyName("startup_site_id")]
    public string StartupSiteId { get; set; } = HomeSiteId;

    [JsonPropertyName("custom_home_image_path")]
    public string CustomHomeImagePath { get; set; } = string.Empty;

    [JsonPropertyName("window_width")]
    public double WindowWidth { get; set; } = 1360;

    [JsonPropertyName("window_height")]
    public double WindowHeight { get; set; } = 860;

    [JsonPropertyName("config_version")]
    public int ConfigVersion { get; set; } = CurrentConfigVersion;

    public static List<SiteItem> CreateDefaultSites() =>
    [
        new()
        {
            Id = HomeSiteId,
            Name = "主页",
            Url = NativeHomeUrl,
            Icon = "🏠",
            Description = "未名湖与博雅塔 · 纯净主页（不触发任何网站登录）",
        },
        new()
        {
            Id = "portal",
            Name = "校内门户",
            Url = PortalBizCenterUrl,
            Icon = "🏛",
            Description = "北京大学校内信息门户 · 信息服务（功能搜索、校园卡、课表、成绩等）",
        },
        new()
        {
            Id = "course",
            Name = "教学网",
            Url = "https://course.pku.edu.cn/",
            Icon = "📚",
            Description = "课程资料、课件与作业提交",
        },
        new()
        {
            Id = "yxt",
            Name = "云学堂",
            Url = "https://byyxt.pupedu.cn/",
            Icon = "🎓",
            Description = "北大博雅云学堂（在线慕课与课程学习）",
        },
        new()
        {
            Id = "practice",
            Name = "思政实践",
            Url = "https://practice.pku.edu.cn/",
            Icon = "🧭",
            Description = "北京大学思政实践平台（实践课程、项目报名与提交）",
        },
        new()
        {
            Id = "disk",
            Name = "北大网盘",
            Url = "https://disk.pku.edu.cn/",
            Icon = "☁",
            Description = "校内高速云盘存储",
        },
        new()
        {
            Id = "mail",
            Name = "北大邮箱",
            Url = "https://mail.pku.edu.cn/",
            Icon = "✉",
            Description = "北京大学官方电子邮件",
        },
        new()
        {
            Id = "its",
            Name = "校园网关",
            Url = "https://its.pku.edu.cn/",
            Icon = "🌐",
            Description = "网络服务、网关认证与账户管理",
        },
        new()
        {
            Id = "elective",
            Name = "选课网",
            Url = "https://elective.pku.edu.cn/",
            Icon = "🗓",
            Description = "本科生/研究生选课系统",
        },
        new()
        {
            Id = "library",
            Name = "图书馆",
            Url = "https://www.lib.pku.edu.cn/",
            Icon = "📖",
            Description = "馆藏检索与电子数据库",
        },
        new()
        {
            Id = "treehole",
            Name = "北大树洞",
            Url = "https://treehole.pku.edu.cn/",
            Icon = "🌲",
            Description = "校内交流社区",
        },
    ];

    public static string GetAppDataDir()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(localAppData, "PKUDesktop");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetWebView2ProfileDir()
    {
        var dir = Path.Combine(GetAppDataDir(), "webview2_profile");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetConfigPath() => Path.Combine(GetAppDataDir(), "config.json");

    public string? BuildWebView2BrowserArguments()
        => BypassSystemProxy ? "--no-proxy-server" : null;

    public static string? NormalizeHttpUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.Any(char.IsWhiteSpace))
        {
            return null;
        }

        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            var colonIndex = trimmed.IndexOf(':');
            var slashIndex = trimmed.IndexOf('/');
            if (colonIndex >= 0 && (slashIndex < 0 || colonIndex < slashIndex))
            {
                var afterColon = slashIndex >= 0
                    ? trimmed[(colonIndex + 1)..slashIndex]
                    : trimmed[(colonIndex + 1)..];
                if (afterColon.Length == 0 || !afterColon.All(char.IsDigit))
                {
                    return null;
                }
            }
            trimmed = "https://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return null;
        }
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }
        if (string.IsNullOrWhiteSpace(uri.Host) || uri.Host.Any(char.IsWhiteSpace))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    public SiteItem GetStartupSite()
    {
        var match = Sites.FirstOrDefault(s => string.Equals(s.Id, StartupSiteId, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            return match;
        }
        return Sites.FirstOrDefault() ?? CreateDefaultSites()[0];
    }

    public void NormalizeAndMigrate()
    {
        Sites = Sites
            .Where(s => !string.IsNullOrWhiteSpace(s.Name) && !string.IsNullOrWhiteSpace(s.Url))
            .ToList();

        if (Sites.Count == 0)
        {
            Sites = CreateDefaultSites();
        }

        foreach (var site in Sites)
        {
            if (string.IsNullOrWhiteSpace(site.Id))
            {
                site.Id = site.Name;
            }
            if (string.IsNullOrWhiteSpace(site.Icon))
            {
                site.Icon = "🔗";
            }
            if (site.Id == "portal" && LegacyPortalUrls.Contains(site.Url.Trim()))
            {
                site.Url = PortalBizCenterUrl;
            }
        }

        if (ConfigVersion < 2)
        {
            var hasYxt = Sites.Any(s =>
                string.Equals(s.Id, "yxt", StringComparison.OrdinalIgnoreCase)
                || s.Url.Contains("byyxt.pupedu.cn", StringComparison.OrdinalIgnoreCase));
            if (!hasYxt)
            {
                var defaultYxt = CreateDefaultSites().First(s => s.Id == "yxt");
                var courseIndex = Sites.FindIndex(s => s.Id == "course");
                var insertAt = courseIndex >= 0 ? courseIndex + 1 : Sites.Count;
                Sites.Insert(insertAt, defaultYxt);
            }
        }

        if (ConfigVersion < 3)
        {
            var hasHome = Sites.Any(s => s.IsNativeHome);
            if (!hasHome)
            {
                var defaultHome = CreateDefaultSites().First(s => s.Id == HomeSiteId);
                Sites.Insert(0, defaultHome);
            }
            StartupSiteId = HomeSiteId;
        }

        if (ConfigVersion < 4)
        {
            var hasPractice = Sites.Any(s =>
                string.Equals(s.Id, "practice", StringComparison.OrdinalIgnoreCase)
                || s.Url.Contains("practice.pku.edu.cn", StringComparison.OrdinalIgnoreCase));
            if (!hasPractice)
            {
                var defaultPractice = CreateDefaultSites().First(s => s.Id == "practice");
                var yxtIndex = Sites.FindIndex(s => s.Id == "yxt");
                var insertAt = yxtIndex >= 0 ? yxtIndex + 1 : Sites.Count;
                Sites.Insert(insertAt, defaultPractice);
            }
        }

        if (ConfigVersion < CurrentConfigVersion)
        {
            ConfigVersion = CurrentConfigVersion;
        }

        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var site in Sites)
        {
            var baseId = string.IsNullOrWhiteSpace(site.Id) ? site.Name.Trim() : site.Id.Trim();
            if (string.IsNullOrWhiteSpace(baseId))
            {
                baseId = "site";
            }

            var candidate = baseId;
            var suffix = 2;
            while (!usedIds.Add(candidate))
            {
                candidate = $"{baseId}-{suffix}";
                suffix++;
            }
            site.Id = candidate;
        }

        if (!Sites.Any(s => string.Equals(s.Id, StartupSiteId, StringComparison.OrdinalIgnoreCase)))
        {
            StartupSiteId = Sites[0].Id;
        }

        if (Theme is not ("light" or "dark"))
        {
            Theme = "dark";
        }

        MaxCachedModules = Math.Clamp(MaxCachedModules, 1, 5);
        WindowWidth = Math.Max(960, WindowWidth);
        WindowHeight = Math.Max(640, WindowHeight);
    }

    public static AppConfig Load(string? path = null)
    {
        var cfgPath = path ?? GetConfigPath();
        if (!File.Exists(cfgPath))
        {
            var fresh = new AppConfig();
            fresh.NormalizeAndMigrate();
            return fresh;
        }

        try
        {
            var json = File.ReadAllText(cfgPath);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            if (loaded is not null)
            {
                loaded.NormalizeAndMigrate();
                return loaded;
            }
            BackupCorruptedConfig(cfgPath);
        }
        catch
        {
            BackupCorruptedConfig(cfgPath);
        }

        var fallback = new AppConfig();
        fallback.NormalizeAndMigrate();
        return fallback;
    }

    private static void BackupCorruptedConfig(string cfgPath)
    {
        try
        {
            if (File.Exists(cfgPath))
            {
                File.Copy(cfgPath, cfgPath + ".bak", overwrite: true);
            }
        }
        catch
        {
            // Best-effort backup only
        }
    }

    public void Save(string? path = null)
    {
        var cfgPath = path ?? GetConfigPath();
        var dir = Path.GetDirectoryName(cfgPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmpPath = $"{cfgPath}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(this, JsonOptions);
        try
        {
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, cfgPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tmpPath))
                {
                    File.Delete(tmpPath);
                }
            }
            catch
            {
                // Ignore cleanup failure on failed save
            }
            throw;
        }
    }
}
