using System.IO;
using PKUDesktop.Controls;
using PKUDesktop.Models;
using PKUDesktop.Services;
using Xunit;

namespace PKUDesktop.Tests;

public class CoreTests
{
    [Fact]
    public void ConfigRoundtripAndMigrationWorks()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"pku_desktop_test_{Guid.NewGuid():N}.json");
        try
        {
            var oldCfg = new AppConfig
            {
                Sites =
                [
                    new SiteItem { Id = "portal", Name = "校内门户", Url = "https://portal.pku.edu.cn/", Icon = "🏛" },
                    new SiteItem { Id = "course", Name = "教学网", Url = "https://course.pku.edu.cn/", Icon = "📚" },
                ],
                ConfigVersion = 1,
                Theme = "dark",
                MaxCachedModules = 3,
            };
            oldCfg.Save(tempFile);

            var loaded = AppConfig.Load(tempFile);
            Assert.Equal(AppConfig.HomeSiteId, loaded.Sites[0].Id);
            Assert.True(loaded.Sites[0].IsNativeHome);
            Assert.Equal(AppConfig.HomeSiteId, loaded.StartupSiteId);
            Assert.Contains(loaded.Sites, s => s.Id == "portal" && s.Url == AppConfig.PortalBizCenterUrl);
            Assert.Contains(loaded.Sites, s => s.Id == "yxt" && s.Url.Contains("byyxt.pupedu.cn"));
            Assert.Contains(loaded.Sites, s => s.Id == "practice" && s.Url.Contains("practice.pku.edu.cn"));
            Assert.Equal(AppConfig.CurrentConfigVersion, loaded.ConfigVersion);
            Assert.Equal(3, loaded.MaxCachedModules);
            Assert.True(loaded.BypassSystemProxy);
            Assert.Equal("--no-proxy-server", loaded.BuildWebView2BrowserArguments());

            loaded.BypassSystemProxy = false;
            Assert.Null(loaded.BuildWebView2BrowserArguments());

            // Verify embedded PKU Home illustration is bundled into the app assembly
            using var artStream = typeof(HomePageView).Assembly.GetManifestResourceStream(HomePageView.ResourceName);
            Assert.NotNull(artStream);
            Assert.True(artStream!.Length > 100_000, $"Expected embedded Home artwork >100KB, got {artStream.Length}");

            Assert.True(HomePageView.IsSupportedImageFile("campus.png"));
            Assert.True(HomePageView.IsSupportedImageFile("campus.JPG"));
            Assert.False(HomePageView.IsSupportedImageFile("notes.txt"));
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void UrlClassificationAndDarkReaderStrategyAvoidDoubleInversion()
    {
        Assert.True(ScriptEngine.IsIaaaLoginUrl("https://iaaa.pku.edu.cn/iaaa/oauth.jsp?appID=portal"));
        Assert.False(ScriptEngine.IsIaaaLoginUrl("https://iaaa.pku.edu.cn/iaaa/app.js"));
        Assert.False(ScriptEngine.IsIaaaLoginUrl("http://iaaa.pku.edu.cn/iaaa/oauth.jsp"));
        Assert.False(ScriptEngine.IsIaaaLoginUrl("https://iaaa.pku.edu.cn:8443/iaaa/oauth.jsp"));
        Assert.False(ScriptEngine.IsIaaaLoginUrl("https://iaaa.pku.edu.cn.evil.example.com/iaaa/oauth.jsp"));
        Assert.False(ScriptEngine.IsIaaaLoginUrl("https://fake-iaaa.pku.edu.cn.attacker.net/"));
        Assert.True(ScriptEngine.IsPortalUrl("https://portal.pku.edu.cn/portal2017/#/bizCenter"));
        Assert.False(ScriptEngine.IsPortalUrl("http://portal.pku.edu.cn/portal2017/"));
        Assert.False(ScriptEngine.IsPortalUrl("https://portal.pku.edu.cn.evil.example.com/"));
        Assert.True(ScriptEngine.IsManualAutofillAllowed("https://mail.pku.edu.cn/"));
        Assert.False(ScriptEngine.IsManualAutofillAllowed("http://mail.pku.edu.cn/"));
        Assert.False(ScriptEngine.IsManualAutofillAllowed("https://mail.pku.edu.cn:8443/"));
        Assert.False(ScriptEngine.IsManualAutofillAllowed("https://its.pku.edu.cn.evil.example.com/"));
        Assert.False(ScriptEngine.IsManualAutofillAllowed("https://example.com/"));

        // PKU-Art native dark sites (including onlineroomse player), Treehole, and empty/about:blank popups skip CDP AutoDarkMode
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://course.pku.edu.cn/", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://elective.pku.edu.cn/", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://iaaa.pku.edu.cn/iaaa/oauth.jsp", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://onlineroomse.pku.edu.cn/player?course_id=1", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("about:blank", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.True(ScriptEngine.IsTreeholeUrl("https://treehole.pku.edu.cn/ch/web/"));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://treehole.pku.edu.cn/ch/web/", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.True(ScriptEngine.ShouldUseNativeAutoDark("https://portal.pku.edu.cn/portal2017/#/bizCenter", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.True(ScriptEngine.ShouldUseNativeAutoDark("https://byyxt.pupedu.cn/", isDark: true, webDarkSync: true, pkuArtEnabled: true));
        Assert.False(ScriptEngine.ShouldUseNativeAutoDark("https://portal.pku.edu.cn/", isDark: false, webDarkSync: true, pkuArtEnabled: true));
    }

    [Fact]
    public void NativeTwoStagePkuArtEngineIsCleanDeduplicatedAndLocalized()
    {
        var bootstrap = ScriptEngine.BuildLightweightBootstrapScript("dark", webDarkSync: true, pkuArtEnabled: true);
        Assert.Contains("__pku_desktop_antiflash", bootstrap);
        Assert.Contains("__pkuDesktopIsArtDark", bootstrap);
        Assert.Contains("__pkuDesktopSyncTheme", bootstrap);
        Assert.Contains("pku-theme", bootstrap);
        Assert.Contains("www.lib.pku.edu.cn", bootstrap);
        Assert.Contains(".detail_nav_bg .st0", bootstrap);
        Assert.Contains(".wrap_mode06::before", bootstrap);
        Assert.Contains(".footer_3 .item", bootstrap);
        Assert.Contains(".backToOldFix", bootstrap);
        Assert.Contains(".grades_container .semester-block", bootstrap);
        Assert.Contains(".layout-vertical-extra.layout-vertical-extra-show", bootstrap);
        Assert.DoesNotContain(".banner_open_time { top:", bootstrap);
        Assert.Contains("border-radius: 14px", bootstrap);
        Assert.DoesNotContain("DarkReader", bootstrap);
        Assert.DoesNotContain("GM_getValue", bootstrap);
        Assert.InRange(bootstrap.Length, 2_000, 60_000);
        Assert.Contains("hsla(0,0%,100%,1)", bootstrap);
        Assert.DoesNotContain("hsla(0,0%,100%,1.8)", bootstrap);
        Assert.Contains("practice.pku.edu.cn", bootstrap);

        var parsed = StartupOptions.Parse(["--site", "library", "--theme=dark"]);
        Assert.Equal("library", parsed.SiteId);
        Assert.Equal("dark", parsed.Theme);

        var stage1Local = PkuArtEngine.BuildStage1StyleEngineScript(initialDark: true, useLocalIcons: true);
        Assert.Contains(PkuArtEngine.VirtualIconBaseUrl, stage1Local);
        Assert.Contains("onlineroomse.pku.edu.cn", stage1Local);
        Assert.Contains("ensureCascadeTail", stage1Local);
        Assert.Contains("__pkuDesktopArtApplyTheme", stage1Local);
        Assert.DoesNotContain("cdn.arthals.ink", stage1Local);
        Assert.DoesNotContain("arcoPaletteStyles", stage1Local);
        Assert.DoesNotContain("animation-delay:.5s", stage1Local);
        Assert.DoesNotContain("ThemeManager", stage1Local);
        Assert.DoesNotContain("initializeThemeToggleButton", stage1Local);
        Assert.DoesNotContain("==UserScript==", stage1Local);

        var stage1Fallback = PkuArtEngine.BuildStage1StyleEngineScript(initialDark: false, useLocalIcons: false);
        Assert.Contains(PkuArtEngine.FallbackCdnIconBaseUrl, stage1Fallback);
        Assert.DoesNotContain("__PKU_ART_ICON_BASE__", stage1Fallback);
        Assert.DoesNotContain("__PKU_ART_INITIAL_DARK__", stage1Fallback);

        var stage2 = PkuArtEngine.BuildStage2FeaturesScript();
        Assert.Contains("initializeBatchDownload", stage2);
        Assert.Contains("initializeDirectDownload", stage2);
        Assert.Contains("removeCourseSerialNumbers", stage2);
        Assert.Contains("refactorIaaaPage", stage2);
        Assert.DoesNotContain("overrideSiteIcons", stage2);
        Assert.DoesNotContain("initializeThemeToggleButton", stage2);
        Assert.DoesNotContain("cdn.arthals.ink", stage2);

        var iconDir = PkuArtEngine.ResolveLocalIconDirectory();
        Assert.NotNull(iconDir);
        Assert.True(Directory.GetFiles(iconDir!, "*.svg").Length >= 20, "Expected bundled PKU-Art SVG icons");
    }

    [Fact]
    public void AutofillGuardCooldownAndResetWork()
    {
        var guard = new AutofillGuard(10.0);
        var url = "https://iaaa.pku.edu.cn/iaaa/oauth.jsp?appID=portal";
        var t0 = DateTimeOffset.UtcNow;

        Assert.True(guard.CanAutoTrigger(url, t0));
        guard.RecordAttempt(url, t0);
        Assert.False(guard.CanAutoTrigger(url, t0.AddSeconds(4)));
        Assert.True(guard.CanAutoTrigger(url, t0.AddSeconds(11)));
        guard.RecordAttempt(url, t0.AddSeconds(11));
        guard.Reset();
        Assert.True(guard.CanAutoTrigger(url, t0.AddSeconds(12)));
    }

    [Fact]
    public void ModuleLruManagerEvictsLeastRecentlyUsed()
    {
        using var lru = new ModuleLruManager();
        lru.TouchOrAdd(new ModuleSession("portal", "门户"), maxCachedModules: 3);
        lru.TouchOrAdd(new ModuleSession("course", "教学网"), maxCachedModules: 3);
        lru.TouchOrAdd(new ModuleSession("yxt", "云学堂"), maxCachedModules: 3);
        Assert.Equal(3, lru.CachedCount);

        // Touch portal so course becomes oldest
        lru.TouchOrAdd(lru.TryGet("portal")!, maxCachedModules: 3);
        lru.TouchOrAdd(new ModuleSession("disk", "网盘"), maxCachedModules: 3);

        Assert.Equal(3, lru.CachedCount);
        Assert.False(lru.Contains("course"));
        Assert.True(lru.Contains("portal"));
        Assert.True(lru.Contains("yxt"));
        Assert.True(lru.Contains("disk"));
    }

    [Fact]
    public void ModuleLruEvictionCallbacksReplacementAndProtectionWork()
    {
        using var lru = new ModuleLruManager();
        var first = new ModuleSession("portal", "门户 v1");
        lru.TouchOrAdd(first, maxCachedModules: 2);

        ModuleSession? evictedOld = null;
        var replacement = new ModuleSession("portal", "门户 v2");
        lru.TouchOrAdd(replacement, maxCachedModules: 2, onBeforeEvict: s => evictedOld = s);
        Assert.Same(first, evictedOld);
        Assert.Same(replacement, lru.TryGet("portal"));
        Assert.Equal(1, lru.CachedCount);

        var oldest = new ModuleSession("home-cache", "最旧模块");
        using var lru2 = new ModuleLruManager();
        lru2.TouchOrAdd(oldest, maxCachedModules: 3);
        lru2.TouchOrAdd(new ModuleSession("a", "A"), maxCachedModules: 3);
        lru2.TouchOrAdd(new ModuleSession("b", "B"), maxCachedModules: 3);
        Assert.True(lru2.Contains("home-cache"));

        var evictedIds = new List<string>();
        lru2.EnforceLimit(1, s => evictedIds.Add(s.ModuleId), protectedModuleId: "home-cache");
        Assert.True(lru2.Contains("home-cache"));
        Assert.False(lru2.Contains("a"));
        Assert.False(lru2.Contains("b"));
        Assert.Equal(1, lru2.CachedCount);
        Assert.DoesNotContain("home-cache", evictedIds);
    }

    [Theory]
    [InlineData("www.pku.edu.cn", "https://www.pku.edu.cn/")]
    [InlineData("  http://portal.pku.edu.cn/path  ", "http://portal.pku.edu.cn/path")]
    [InlineData("https://iaaa.pku.edu.cn:8443/oauth", "https://iaaa.pku.edu.cn:8443/oauth")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("data:text/html,hello", null)]
    [InlineData("file:///C:/Windows/win.ini", null)]
    [InlineData("ftp://example.com/file", null)]
    [InlineData("mailto:a@b.com", null)]
    [InlineData("https://", null)]
    [InlineData("https://exa mple.com/", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void NormalizeHttpUrlValidatesSchemeHostAndWhitespace(string? raw, string? expected)
    {
        Assert.Equal(expected, AppConfig.NormalizeHttpUrl(raw));
    }

    [Fact]
    public void CorruptedConfigIsBackedUpAndDuplicateIdsAreNormalized()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"pku_cfg_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var cfgPath = Path.Combine(tempDir, "config.json");
            File.WriteAllText(cfgPath, "{ this is not valid json !!!");
            var fallback = AppConfig.Load(cfgPath);
            Assert.NotEmpty(fallback.Sites);
            Assert.True(File.Exists(cfgPath + ".bak"));
            Assert.Equal("{ this is not valid json !!!", File.ReadAllText(cfgPath + ".bak"));

            var dupCfg = new AppConfig
            {
                Sites =
                [
                    new SiteItem { Id = "dup", Name = "站点A", Url = "https://a.pku.edu.cn/" },
                    new SiteItem { Id = "dup", Name = "站点B", Url = "https://b.pku.edu.cn/" },
                    new SiteItem { Id = "", Name = "站点C", Url = "https://c.pku.edu.cn/" },
                    new SiteItem { Id = "dup", Name = "dup-2", Url = "https://d.pku.edu.cn/" },
                ],
                ConfigVersion = AppConfig.CurrentConfigVersion,
            };
            dupCfg.NormalizeAndMigrate();
            Assert.Equal(4, dupCfg.Sites.Count);
            Assert.Equal(4, dupCfg.Sites.Select(s => s.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(dupCfg.Sites, s => Assert.False(string.IsNullOrWhiteSpace(s.Id)));

            dupCfg.Save(cfgPath);
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
            var roundtripped = AppConfig.Load(cfgPath);
            Assert.Equal(4, roundtripped.Sites.Count);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void StartupOptionsSupportsAllowMultipleAndMissingValues()
    {
        var legacy = new StartupOptions("portal", "dark");
        Assert.False(legacy.AllowMultiple);

        Assert.False(StartupOptions.Parse(["--site", "portal"]).AllowMultiple);
        Assert.True(StartupOptions.Parse(["--allow-multiple"]).AllowMultiple);
        Assert.True(StartupOptions.Parse(["--ALLOW-MULTIPLE", "--site", "portal"]).AllowMultiple);

        Assert.Null(StartupOptions.Parse(["--site"]).SiteId);
        Assert.Null(StartupOptions.Parse(["--theme"]).Theme);
        var mixed = StartupOptions.Parse(["--site", "--theme", "--allow-multiple"]);
        Assert.Null(mixed.SiteId);
        Assert.Null(mixed.Theme);
        Assert.True(mixed.AllowMultiple);
    }

    [Fact]
    public void AutofillAndArtScriptsEnforceOriginWhitelistAndSafeDomUsage()
    {
        var autoJs = ScriptEngine.BuildAutofillJs("u\"</script>\n1", "p'\\<>&", autoSubmit: true, iaaaOnly: true);
        Assert.StartsWith("(() => {", autoJs);
        Assert.Contains("if (location.protocol !== \"https:\")", autoJs);
        Assert.Contains("blocked_host", autoJs);
        Assert.Contains("iaaa.pku.edu.cn", autoJs);
        Assert.DoesNotContain("\"its.pku.edu.cn\"", autoJs);
        Assert.DoesNotContain("input[id*='user']", autoJs);
        Assert.Contains("requestSubmit()", autoJs);
        Assert.Contains("form.action", autoJs);
        Assert.Contains("new URL(action, window.location.href)", autoJs);
        Assert.Contains("\\u003C", autoJs);
        Assert.DoesNotContain("u\"</script>", autoJs);

        var manualJs = ScriptEngine.BuildAutofillJs("user", "pass", autoSubmit: false, force: true);
        Assert.Contains("\"its.pku.edu.cn\"", manualJs);
        Assert.Contains("\"mail.pku.edu.cn\"", manualJs);
        Assert.Contains("input[name='user']", manualJs);

        var stage1 = PkuArtEngine.BuildStage1StyleEngineScript(initialDark: false, useLocalIcons: true);
        Assert.Contains("TRUSTED_MESSAGE_ORIGINS", stage1);
        Assert.Contains("https://onlineroomse.pku.edu.cn", stage1);
        Assert.Contains("window.location.origin", stage1);
        Assert.Contains("event.origin", stage1);

        var stage2 = PkuArtEngine.BuildStage2FeaturesScript();
        Assert.DoesNotContain("JWT_STORAGE_KEY", stage2);
        Assert.DoesNotContain("PKU_ART_DIRECT_DOWNLOAD_JWT", stage2);
        Assert.Contains("const originalSend = XMLHttpRequest.prototype.send;", stage2);
        Assert.DoesNotContain("originalSetRequestHeader", stage2);
        Assert.Contains("safeDownloadHref", stage2);
        Assert.Contains("parsedDownload.protocol === \"http:\"", stage2);

        Assert.Contains("#courseMenuPalette_contents>li:not(.divider)", stage1);
        Assert.Contains("overflow:visible!important", stage1);
        Assert.Contains("border-top:none!important", stage1);
        Assert.Contains("top:60px!important;left:0!important;bottom:0!important", stage1);
        Assert.Contains("classin\\S*$/i", stage1);
        Assert.Contains("white-space:nowrap!important", stage1);
        Assert.Contains("height:calc(100vh - 68px)!important", stage1);
        Assert.Contains("font-size:clamp(14px,1.9vw,18pt)!important", stage1);
        Assert.Contains("nav.navigationPane:after{display:none!important", stage1);
        Assert.Contains("#menuWrap>.menuWrap-inner", stage1);
        Assert.Contains("forceUncollapseStyles", stage2);
        Assert.Contains("fixVideoPlayLayout", stage2);
        Assert.Contains("iframe[src*=\\\"onlineroomse\\\" i]", stage1);
    }

    [Fact]
    public void CredentialStoreIsolatedRoundtripWorks()
    {
        var store = new CredentialStore($"PKUDesktop.UnitTest.{Guid.NewGuid():N}", allowLegacyFallback: false);
        try
        {
            Assert.Null(store.Load());
            store.Save("2100012345", "Test!Pass#88");
            var loaded = store.Load();
            Assert.NotNull(loaded);
            Assert.Equal("2100012345", loaded.Username);
            Assert.Equal("Test!Pass#88", loaded.Password);
            store.Clear();
            Assert.Null(store.Load());
        }
        finally
        {
            store.Clear();
        }
    }
}
