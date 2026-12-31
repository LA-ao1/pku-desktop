using System.Text.Json;

namespace PKUDesktop.Services;

/// <summary>
/// Cooldown guard preventing repeated auto-submit loops on login pages.
/// </summary>
public sealed class AutofillGuard
{
    private readonly TimeSpan _cooldown;
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;
    private string _lastUrlKey = string.Empty;

    public AutofillGuard(double cooldownSeconds = 12.0)
    {
        _cooldown = TimeSpan.FromSeconds(cooldownSeconds);
    }

    public bool CanAutoTrigger(string url, DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        var key = NormalizeKey(url);
        return !(string.Equals(key, _lastUrlKey, StringComparison.OrdinalIgnoreCase)
            && (current - _lastAttempt) < _cooldown);
    }

    public void RecordAttempt(string url, DateTimeOffset? now = null)
    {
        _lastAttempt = now ?? DateTimeOffset.UtcNow;
        _lastUrlKey = NormalizeKey(url);
    }

    public void Reset()
    {
        _lastAttempt = DateTimeOffset.MinValue;
        _lastUrlKey = string.Empty;
    }

    private static string NormalizeKey(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url;
        }
        return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}";
    }
}

/// <summary>
/// High-performance script builder:
/// - Non-PKU-Art sites get a lightweight anti-flash + polish CSS script while native
///   Chromium C++ AutoDarkMode (CDP Emulation.setAutoDarkModeOverride) handles dark mode at 60fps.
/// - PKU-Art hosts (course/elective/iaaa/onlineroomse) are styled at DocumentCreated by the
///   native two-stage PkuArtEngine with zero-frame FOUC and unified theme sync.
/// </summary>
public static class ScriptEngine
{
    private static readonly HashSet<string> IaaaHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "iaaa.pku.edu.cn",
    };

    private static readonly HashSet<string> PortalHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "portal.pku.edu.cn",
    };

    private static readonly HashSet<string> ManualAutofillHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "iaaa.pku.edu.cn",
        "its.pku.edu.cn",
        "mail.pku.edu.cn",
    };

    private static readonly HashSet<string> TreeholeHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "treehole.pku.edu.cn",
    };

    public static bool IsIaaaLoginUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort)
        {
            return false;
        }
        if (!IaaaHosts.Contains(uri.Host))
        {
            return false;
        }
        var lowerPath = uri.AbsolutePath.ToLowerInvariant();
        return !(lowerPath.EndsWith(".js") || lowerPath.EndsWith(".css") || lowerPath.EndsWith(".png")
            || lowerPath.EndsWith(".jpg") || lowerPath.EndsWith(".svg") || lowerPath.EndsWith(".ico"));
    }

    public static bool IsPortalUrl(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && PortalHosts.Contains(uri.Host);

    public static bool IsManualAutofillAllowed(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && ManualAutofillHosts.Contains(uri.Host);

    public static bool IsPkuArtNativeDarkUrl(string url)
        => PkuArtEngine.IsSupportedUrl(url);

    public static bool IsTreeholeUrl(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && TreeholeHosts.Contains(uri.Host);

    /// <summary>
    /// Decide whether native Chromium CDP AutoDarkMode should be enabled for this URL.
    /// Enabled on non-PKU-Art HTTP(S) sites in dark mode; disabled on empty/about:blank popups,
    /// PKU Treehole (uses native pku-theme), and PKU-Art native dark sites to prevent double-inversion flicker.
    /// </summary>
    public static bool ShouldUseNativeAutoDark(string url, bool isDark, bool webDarkSync, bool pkuArtEnabled)
    {
        if (!isDark || !webDarkSync)
        {
            return false;
        }
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }
        if (IsTreeholeUrl(url))
        {
            return false;
        }
        return !(pkuArtEnabled && PkuArtEngine.IsSupportedUrl(url));
    }

    /// <summary>
    /// Lightweight DocumentCreated bootstrap for EVERY WebView2:
    /// - Instant anti-FOUC background paint before first frame
    /// - Per-site polish CSS (including Blackboard consent modal dark contrast fix)
    /// - Single-source-of-truth live theme sync bridge for PkuArtEngine
    /// </summary>
    public static string BuildLightweightBootstrapScript(string initialTheme, bool webDarkSync, bool pkuArtEnabled)
    {
        var themeJson = JsonSerializer.Serialize(initialTheme == "dark" ? "dark" : "light");
        var webSyncFlag = webDarkSync ? "true" : "false";
        var artEnabledFlag = pkuArtEnabled ? "true" : "false";

        return $$"""
(() => {
  if (window.__pkuDesktopLightBootstrapped) return;
  window.__pkuDesktopLightBootstrapped = true;

  const host = (window.location.hostname || "").toLowerCase();
  const isPkuArtNativeHost =
    host === "course.pku.edu.cn" ||
    host === "elective.pku.edu.cn" ||
    host === "iaaa.pku.edu.cn" ||
    host === "onlineroomse.pku.edu.cn";
  const isTreeholeHost = host === "treehole.pku.edu.cn";

  let currentTheme = {{themeJson}};
  let currentWebDarkSync = {{webSyncFlag}};
  let currentPkuArtEnabled = {{artEnabledFlag}};
  const effectiveDark = () => currentTheme === "dark" && currentWebDarkSync;
  const effectiveMode = () => (effectiveDark() ? "dark" : "light");

  window.__pkuDesktopIsArtDark = effectiveDark;

  // Sync PKU Treehole's native theme ("pku-theme") before Vue/Pinia initializes
  if (isTreeholeHost) {
    try {
      window.localStorage.setItem("pku-theme", effectiveMode());
    } catch (_err) {}
  }

  // 1. Zero-Flash Anti-FOUC background paint before first frame
  const ANTI_FLASH_ID = "__pku_desktop_antiflash";
  const POLISH_STYLE_ID = "__pku_desktop_site_polish";

  const applyAntiFlash = () => {
    const root = document.documentElement;
    if (!root) return;
    const dark = effectiveDark();

    if (isPkuArtNativeHost && currentPkuArtEnabled) {
      root.classList.toggle("pku-art-dark", dark);
      root.classList.toggle("pku-art-light", !dark);
    }

    if (!dark && !(isPkuArtNativeHost && currentPkuArtEnabled)) {
      return;
    }

    const bg = isPkuArtNativeHost && currentPkuArtEnabled
      ? (dark ? "#191919" : "#FFFFFF")
      : "#191919";

    if (!document.getElementById(ANTI_FLASH_ID)) {
      const style = document.createElement("style");
      style.id = ANTI_FLASH_ID;
      style.textContent = `html, body { background-color: ${bg} !important; }`;
      (document.head || root).appendChild(style);
    }
  };

  window.__pkuDesktopRemoveAntiFlash = () => {
    const el = document.getElementById(ANTI_FLASH_ID);
    if (el) el.remove();
  };

  if (document.documentElement) {
    applyAntiFlash();
  } else {
    const obs = new MutationObserver(() => {
      if (document.documentElement) {
        applyAntiFlash();
        obs.disconnect();
      }
    });
    obs.observe(document, { childList: true });
  }

  // 2. Per-site lightweight visual polish CSS
  const buildPolishCss = () => {
    const dark = effectiveDark();
    const usesNativeDark = isTreeholeHost || (isPkuArtNativeHost && currentPkuArtEnabled) || host === "www.lib.pku.edu.cn" || host.endsWith(".lib.pku.edu.cn");
    const thumb = dark ? "rgba(148, 159, 178, 0.28)" : "rgba(100, 112, 133, 0.30)";
    const thumbHover = dark ? "rgba(225, 29, 72, 0.55)" : "rgba(166, 16, 40, 0.50)";

    // IMPORTANT: Never emit `color-scheme: dark` on CDP AutoDarkMode sites (e.g. portal.pku.edu.cn),
    // because Chromium's Emulation.setAutoDarkModeOverride opts out when a page declares dark color-scheme.
    let css = `
      :root {
        --pku-sb-thumb: ${thumb};
        --pku-sb-track: transparent;
        ${usesNativeDark ? `color-scheme: ${dark ? "dark" : "light"};` : ""}
        accent-color: ${dark ? "#E11D48" : "#A61028"};
        scrollbar-width: thin;
        scrollbar-color: var(--pku-sb-thumb) var(--pku-sb-track);
      }
      @supports not (scrollbar-color: auto) {
        :root { scrollbar-width: auto; }
        ::-webkit-scrollbar { width: 7px; height: 7px; }
        ::-webkit-scrollbar-track { background: var(--pku-sb-track); }
        ::-webkit-scrollbar-thumb { background: var(--pku-sb-thumb); border-radius: 999px; }
        ::-webkit-scrollbar-thumb:hover { background: ${thumbHover}; }
      }
      body { -webkit-font-smoothing: antialiased; text-rendering: optimizeLegibility; }
    `;

    if (host === "portal.pku.edu.cn") {
      css += `
        input[placeholder*="功能搜索"], .search-input, .search-box input { border-radius: 999px !important; transition: box-shadow .2s ease, border-color .2s ease !important; }
        input[placeholder*="功能搜索"]:focus, .search-input:focus { box-shadow: 0 0 0 3px rgba(154,17,35,.22) !important; }
        .biz-item, .app-item, .service-item, li.item, .favorite-item, .grid-item, .card, .service-card, .panel { border-radius: 14px !important; transition: transform .16s ease, background-color .16s ease !important; }
        .app-icon, .service-icon, .biz-icon, .icon-wrap, .icon-wrapper, .icon-box, .menu-icon { border-radius: 14px !important; overflow: hidden !important; }
        button, .el-button { border-radius: 10px !important; }
        .biz-item:hover, .app-item:hover, .service-item:hover, li.item:hover { transform: translateY(-2px); }
      `;
      if (dark) {
        css += `
          .app-name, .service-name, .biz-name, .item-title, .service-title, .card-title, .card-label, .el-form-item__label { color: #ECEFF4 !important; }
          .app-desc, .service-desc, .card-desc { color: #B4BCCB !important; }
        `;
      }
    } else if (host === "byyxt.pupedu.cn") {
      css += `
        .el-card, .course-item, .course-card, [class*="course-card"] { border-radius: 14px !important; overflow: hidden !important; transition: transform .18s ease, box-shadow .18s ease !important; }
        .el-card:hover, .course-card:hover, [class*="course-card"]:hover { transform: translateY(-2px); }
        .el-tree-node__content { border-radius: 8px !important; margin: 2px 4px !important; transition: background-color .15s ease !important; }
        .el-button, button, .btn { border-radius: 10px !important; }
        .el-tag, .tab-pill { border-radius: 999px !important; }
        .el-tabs__item { border-radius: 8px !important; }
        .el-avatar, .avatar { border-radius: 50% !important; }
        .icon-badge, .course-icon, .card-icon { border-radius: 12px !important; }
        video, .xgplayer, .xgplayer video { filter: none !important; }
      `;
      if (dark) {
        css += `
          .el-tabs__item { color: #B4BCCB !important; }
          .el-tabs__item.is-active, .el-tabs__item:hover { color: #79C0FF !important; }
          .el-card, .el-table, .el-table th, .el-table tr, .el-table td, .el-tree { background-color: #181C24 !important; color: #ECEFF4 !important; }
          .el-tree-node__content:hover { background-color: #252C39 !important; }
          .el-input__inner, .el-textarea__inner { background-color: #12161E !important; color: #ECEFF4 !important; }
        `;
      }
    } else if (host === "course.pku.edu.cn") {
      const modalBg = dark ? "#1F1F1F" : "#FFFFFF";
      const menuBg = dark ? "#1F1F1F" : "#FFFFFF";
      const inputBg = dark ? "#141414" : "#FFFFFF";
      const modalText = dark ? "#F2F2F2" : "#141414";
      const modalBorder = dark ? "#2E2E2E" : "#E5E5E5";
      const linkColor = dark ? "#E06C7D" : "#8F001A";
      css += `
        div.lb-wrapper {
          background-color: ${modalBg} !important;
          border: 1px solid ${modalBorder} !important;
          border-radius: 8px !important;
          box-shadow: none !important;
          padding: 22px 26px !important;
          max-height: 82vh !important;
          overflow-y: auto !important;
          box-sizing: border-box !important;
        }
        div.lb-wrapper, div.lb-wrapper h1, div.lb-wrapper h2, div.lb-wrapper h3,
        div.lb-wrapper p, div.lb-wrapper div, div.lb-wrapper span, div.lb-wrapper li,
        div.lb-wrapper label { color: ${modalText} !important; }
        div.lb-wrapper a { color: ${linkColor} !important; text-decoration: underline !important; }
        div.lb-wrapper #agree_button, div.lb-wrapper button, div.lb-wrapper input[type="submit"],
        div.lb-wrapper input[type="button"], div.lb-wrapper .button-1 {
          background: #A8162B !important; color: #FFFFFF !important; border: none !important;
          border-radius: 6px !important; padding: 8px 22px !important; font-size: 14px !important;
          font-weight: 600 !important; cursor: pointer !important;
        }
        div.lb-wrapper #agree_button:hover, div.lb-wrapper button:hover, div.lb-wrapper .button-1:hover { background: #BE1D35 !important; }
        .cmdiv, .contextMenuContainer, .menuContainer, .popupMenu, .ui-tooltip, .qtip { border-radius: 8px !important; background-color: ${menuBg} !important; color: ${modalText} !important; border: 1px solid ${modalBorder} !important; box-shadow: none !important; }
        .cmdiv a, .cmdiv li, .contextMenuContainer a, .contextMenuContainer li, .contextMenuContainer span, .contextMenuContainer div { color: ${modalText} !important; }
        select, textarea, input[type="text"], input[type="password"], input[type="search"], .cm-input { border-radius: 6px !important; background-color: ${inputBg} !important; color: ${modalText} !important; border-color: ${modalBorder} !important; }
        option { background-color: ${menuBg} !important; color: ${modalText} !important; }
      `;
    } else if (host === "www.lib.pku.edu.cn" || host.endsWith(".lib.pku.edu.cn")) {
      // Responsive desktop header prevents .nav2 ("交流互动") from colliding with absolute .top_links ("欢迎，xxx")
      css += `
        @media (min-width: 769px) {
          .header > .row { display: flex !important; align-items: center !important; justify-content: space-between !important; gap: clamp(8px,1.4vw,24px) !important; width: auto !important; max-width: none !important; padding: 0 clamp(14px,2.2vw,36px) !important; box-sizing: border-box !important; }
          .header .logo { position: static !important; transform: none !important; flex: 0 1 clamp(136px,18vw,240px) !important; min-width: 128px !important; }
          .header .logo1 { width: 100% !important; }
          .header .nav2 { position: static !important; margin: 0 !important; flex: 1 1 auto !important; min-width: 0 !important; }
          .header .nav2 > ul { display: flex !important; align-items: center !important; justify-content: center !important; gap: clamp(10px,1.8vw,34px) !important; flex-wrap: nowrap !important; }
          .header .nav2 > ul > li { margin: 0 !important; flex: 0 0 auto !important; white-space: nowrap !important; }
          .header .nav2 a { font-size: clamp(13px,1.2vw,17px) !important; white-space: nowrap !important; }
          .header .top_links { position: static !important; transform: none !important; flex: 0 0 auto !important; display: flex !important; align-items: center !important; gap: clamp(6px,.8vw,14px) !important; white-space: nowrap !important; }
          .header .top_links .item, .header .top_links .search_link { margin: 0 !important; flex-shrink: 0 !important; }
          .header .top_links .log_info { font-size: clamp(12px,1.05vw,15px) !important; white-space: nowrap !important; }
        }
        @media (max-width: 1280px) and (min-width: 769px) {
          .index_02a > ul { overflow-x: auto !important; }
          .index_02a > ul > li { min-width: 152px !important; margin-right: 4% !important; }
        }
      `;
      // Preserve official Peking University Library layout verbatim; in dark mode only adapt colors/surfaces.
      if (dark) {
        css += `
          html,body,.home_box,.content,.wrap_sub_banner { background-color: #11141A !important; background-image: none !important; }
          .content_box,.wrap_mode01,.mode01,.mode02,.mode02::before,.mode02::after,.mode03,.mode04,.mode05,.mode06,.wrap_mode06,.wrap_fix_scroll,.fix_scroll,.side_menu { background-image: none !important; }
          .content_box,.wrap_mode01,.mode01,.mode02,.mode03,.mode04,.mode05,.mode06,.wrap_mode06,.wrap_fix_scroll,.fix_scroll,.side_menu { background-color: transparent !important; }
          .mode02::before,.mode02::after,.index_02a1 .tip::before,.index_02a1 .tip::after,.wrap_mode06::before { background-color: #11141A !important; background-image: none !important; }
          .top_fix_swiper::before { border-color: rgba(255,255,255,.18) !important; }
          .top_fix_swiper .title { color: #9AA4B5 !important; opacity: .85 !important; }
          .home_box:not([num='0']) .top_fix_swiper .swiper-slide-active .title { color: #F2B866 !important; opacity: 1 !important; }
          .home_box:not([num='0']) .top_fix_swiper .swiper-slide-active .title::before { background: #F2B866 !important; }
          .top_menu_btn i { color: #C2CBD8 !important; }
          .top_menu_btn svg { fill: #C2CBD8 !important; }
          .top_menu { background: rgba(20,24,32,.94) !important; border-left: 1px solid rgba(255,255,255,.12) !important; }
          img,video,canvas,.banner_pictures .img,.sub_banner { filter: none !important; }
          .home_nav,.home_nav::before,.home_nav3 { background-color: #161A22 !important; background-image: none !important; }
          .home_nav { border-right: 1px solid rgba(255,255,255,.08) !important; }
          .side_search .search { background-color: rgba(12,15,21,.72) !important; border-color: rgba(255,255,255,.26) !important; }
          .side_search .cover,.side_search .cover2,.home_nav.show_search .side_search .search input.notxt,.search_select .t { color: #ECEFF4 !important; }
          .nav a { color: #ECEFF4 !important; }
          .nav li.active a,.nav a:hover { color: #F2B866 !important; }
          .detail_nav::before { display: none !important; }
          .detail_nav_bg .st0,.detail_nav2_bg .st0 { fill: #1A1F29 !important; }
          .detail_nav_bg .st1,.detail_nav2_bg .st1 { stroke: rgba(242,184,102,.45) !important; }
          .detail_nav a,.detail_nav2 a { color: #ECEFF4 !important; }
          .detail_nav a:hover,.detail_nav2 a:hover,.detail_nav a.current,.detail_nav2 a.current { color: #F2B866 !important; }
          .detail_nav a::before,.detail_nav2 a::before { border-color: rgba(242,184,102,.6) !important; }
          .banner_open_time svg path { fill: rgba(17,20,26,.58) !important; stroke: rgba(255,255,255,.35) !important; }
          .banner_open_time,.banner_open_time *,.banner .top_links .item,.banner .top_links .log_out,.banner_pictures .title { color: #FFFFFF !important; }
          .banner .top_links .box,.header .top_links .item em { background: #1B2029 !important; color: #ECEFF4 !important; border: 1px solid rgba(255,255,255,.12) !important; }
          .banner .top_links .box a { color: #ECEFF4 !important; }
          .banner .top_links .box a:hover { color: #F2B866 !important; }
          .hot_links_box .customize a { background: #1C222D !important; color: #F2B866 !important; border: 1px solid rgba(242,184,102,.52) !important; }
          .header { background-color: #141820 !important; background-image: none !important; border-bottom: 1px solid rgba(255,255,255,.08) !important; }
          .header .logo svg,.header .logo svg path,.header .logo svg polygon { fill: #E6EDF3 !important; }
          .header a,.header span,.nav2 a { color: #ECEFF4 !important; }
          .header a:hover,.nav2 a:hover,.nav2 li.active a,.nav2 > ul > li.current > a,.nav2 > ul > li > a.current { color: #F2B866 !important; }
          .header .top_links .item,.header .top_links .search_link { background-image: none !important; background-color: rgba(255,255,255,.08) !important; border: 1px solid rgba(255,255,255,.16) !important; border-radius: 50% !important; color: #ECEFF4 !important; }
          .header .top_links .item.log_info { background: transparent !important; border: none !important; border-radius: 0 !important; }
          .header .top_links .item:not(.log_info):hover,.header .top_links .search_link:hover { background-color: rgba(255,255,255,.18) !important; color: #FFFFFF !important; }
          .channel_title,.channel_title a,.index_01b .title,.index_01b a,.index_01c .title,.index_01c a,.index_01d .title,.index_01d a,.index_02a a,.index_02a .title,.index_02a1 .title,.index_06a > h3,.index_06b > h3 { color: #ECEFF4 !important; }
          .index_01b .time,.index_01c .time,.index_02a1 .info,.index_06a .title,.index_06b .item { color: #B4BCCB !important; }
          .index_01c .item,.index_01d .item { background-color: #181C24 !important; border-color: rgba(255,255,255,.1) !important; }
          .index_01d .item { border-left-color: #D49B4B !important; }
          .index_02a > ul > li > .item { border-left-color: rgba(255,255,255,.1) !important; border-right-color: rgba(255,255,255,.1) !important; }
          .index_02a > ul .time_box,.index_02a > ul .time_box span { color: #F2B866 !important; }
          .mode02 .side_month_box .st0 { fill: #1A1F29 !important; stroke: rgba(242,184,102,.55) !important; }
          .mode02 .side_month_box .st1,.mode02 .side_month_box .st2 { stroke: rgba(242,184,102,.5) !important; }
          .mode02 .side_month_box .year,.mode02 .side_month_box .month { color: #ECEFF4 !important; }
          .index_02a .cal_btn svg { fill: #F2B866 !important; }
          .index_02a .cal_btn .border { stroke: rgba(242,184,102,.55) !important; }
          .index_02a .cal_btn2 .title { color: #F2B866 !important; }
          .sub_more { color: #ECEFF4 !important; border-bottom-color: #D49B4B !important; }
          .sub_more::before,.sub_more::after { border-bottom-color: #D49B4B !important; }
          .sub_more:hover { color: #F2B866 !important; }
          .footer { background-color: #141820 !important; border-top: 1px solid rgba(255,255,255,.08) !important; }
          .footer_1 .item::before,.footer_1 .item::after { background-color: #1C222D !important; background-image: none !important; border-color: rgba(255,255,255,.22) !important; }
          .footer_1 .bg { background-color: #1C222D !important; background-image: none !important; border: none !important; }
          .footer_1 .item:hover::before,.footer_1 .item:hover::after,.footer_1 .item:hover .bg { background-color: #252D3B !important; border-color: rgba(242,184,102,.55) !important; }
          .footer_1 .title::before { background: #F2B866 !important; opacity: .85 !important; }
          .footer h3,.footer_1 h3,.footer_2 h3 { color: #F5F7FA !important; }
          .footer_1 .title { color: #ECEFF4 !important; }
          .footer_1 .title:hover { color: #F2B866 !important; }
          .footer_2 .item,.copy_right { color: #DCE2EC !important; }
          .footer_2 .ico { background-color: rgba(255,255,255,.12) !important; color: #ECEFF4 !important; }
          .footer_3 .item,.index_06c .item { background-image: none !important; background-color: #1E2430 !important; border: 1px solid rgba(255,255,255,.22) !important; border-radius: 50% !important; }
          .footer_3 .item .ico { color: #ECEFF4 !important; }
          .footer_3 .item:hover { background-color: #2A3242 !important; border-color: rgba(242,184,102,.6) !important; }
          .footer_3 .item:hover .ico { color: #F2B866 !important; }
          .footer_3 .item .alert_box { background: #FFFFFF !important; padding: 6px !important; border-radius: 8px !important; }
          .footer_feedback,.footer_feedback::before { background-color: #202736 !important; background-image: none !important; color: #ECEFF4 !important; }
          .footer_feedback i { color: #C2CBD8 !important; }
          .footer_feedback:hover,.footer_feedback:hover::before { background-color: #2A3346 !important; color: #F2B866 !important; }
          .footer_feedback:hover i { color: #F2B866 !important; }
          .index_06a .item { background-image: none !important; background-color: #1C222D !important; border: 1px solid rgba(255,255,255,.16) !important; border-radius: 10px !important; }
          .index_06a .item::before { display: none !important; }
          .page_article,.article_control,.sub_article_side,.sub_0210 { background-color: #161A22 !important; background-image: none !important; border-color: rgba(255,255,255,.08) !important; color: #ECEFF4 !important; }
          .article,.preset_style_article,.article p,.article li,.article div,.article span,.sub_article_side h3,.sub_article_side a { color: #E2E8F0 !important; }
          .article p,.article span,.article div,.preset_style_article p,.preset_style_article span { background-color: transparent !important; }
          .article h1,.article h2,.article h3,.article .title1 { color: #F5F7FA !important; }
          .article .link1,.article .link2,.preset_style_article .link1,.preset_style_article .link2 { background-color: #1E2430 !important; color: #ECEFF4 !important; }
          .wrap_fix_scroll .fix_scroll::before { background: rgba(255,255,255,.18) !important; }
          .side_menu .item,.side_menu .lv1,.side_menu .lv2,.side_menu .lv3,.side_menu a { color: #BAC4D6 !important; }
          .side_menu .on,.side_menu .current,.side_menu .item:hover,.side_menu a:hover { color: #F2B866 !important; }
          .side_menu .lv1::before,.side_menu .lv2::before { background: #647087 !important; }
          .side_menu .on::before,.side_menu .current::before { background: #F2B866 !important; }
          .bread,.bread a { color: #B4BCCB !important; }
          .sub_menu_title { color: #ECEFF4 !important; }
          .article_author span { background-color: #161A22 !important; color: #A6B0C2 !important; }
          .share_box .share_btn,.share_box .gotop { background-color: #1D222D !important; color: #ECEFF4 !important; border: 1px solid rgba(255,255,255,.12) !important; }
          table,tr,th,td,.fc-view,.fc-scrollgrid,.fc-daygrid-day,.fc-col-header-cell { background-color: #181C24 !important; color: #ECEFF4 !important; border-color: rgba(255,255,255,.1) !important; }
          table th,th.fc-col-header-cell { background-color: #1F2530 !important; }
          #calendar { background-color: #161A22 !important; }
        `;
      }
    } else if (host === "disk.pku.edu.cn") {
      css += `
        button, .btn, .icon-btn, input[type="text"], input[type="search"] { border-radius: 10px !important; }
        .file-item, .list-item, .card, .panel, .modal-content, .ant-card, .ant-modal-content, table { border-radius: 14px !important; }
        tr, .file-item { transition: background-color .14s ease !important; }
      `;
      if (dark) {
        css += `
          .card, .panel, .file-item:hover, tr:hover { background-color: #1B202B !important; color: #ECEFF4 !important; }
          .file-name, td, th, .list-title { color: #ECEFF4 !important; }
        `;
      }
    } else if (host === "mail.pku.edu.cn") {
      css += `
        .login-box, .loginBox, #loginBox, .login_card, form[name="loginForm"] { border-radius: 12px !important; }
        input, button, .btn, .icon-btn, .toolbar-btn { border-radius: 10px !important; }
        .mail-item, .mail-list, .list-item, .card, .panel, .modal-content { border-radius: 12px !important; }
      `;
      if (dark) {
        css += `
          .mail-item, .list-item, .card, .panel { background-color: #181C24 !important; color: #ECEFF4 !important; }
          .mail-title, .mail-subject, .list-subject, td, th, .label { color: #ECEFF4 !important; }
        `;
      }
    } else if (host === "its.pku.edu.cn") {
      css += `
        .card, .panel, .box { border-radius: 14px !important; }
        table, .modal-content { border-radius: 12px !important; }
        input, button, .btn, .icon-btn { border-radius: 10px !important; }
      `;
      if (dark) {
        css += `
          .card, .panel, .box { background-color: #181C24 !important; color: #ECEFF4 !important; border-color: rgba(255,255,255,.1) !important; }
          td, th, label, .form-label { color: #ECEFF4 !important; }
          .help-block, .hint, small { color: #B4BCCB !important; }
        `;
      }
    } else if (host === "practice.pku.edu.cn") {
      const navBg = dark ? "#161B22" : "#FFFFFF";
      const navBorder = dark ? "#2A313D" : "#E5E9F0";
      const btnBg = dark ? "#B81D31" : "#9A0E22";
      const btnHover = dark ? "#CF283E" : "#820B1C";
      css += `
        .navbar, .navbar.bg-body-tertiary { background-color: ${navBg} !important; border-bottom: 1px solid ${navBorder} !important; box-shadow: 0 1px 3px ${dark ? "rgba(0,0,0,.28)" : "rgba(15,23,42,.05)"} !important; }
        .btn-pku { border-radius: 8px !important; padding: 7px 18px !important; font-size: 14px !important; font-weight: 600 !important; background: ${btnBg} !important; color: #FFFFFF !important; border: 1px solid transparent !important; box-shadow: none !important; transition: background-color 160ms cubic-bezier(.22,1,.36,1), transform 160ms cubic-bezier(.22,1,.36,1) !important; }
        .btn-pku:hover { background: ${btnHover} !important; color: #FFFFFF !important; }
        .btn-pku:active { transform: scale(.985); }
        .btn:not(.btn-pku), button, input, select, textarea { border-radius: 8px !important; transition: border-color 160ms ease, background-color 160ms ease !important; }
        .card, .panel, .box, .modal-content, .dropdown-menu, .alert { border-radius: 10px !important; box-shadow: 0 2px 10px ${dark ? "rgba(0,0,0,.22)" : "rgba(15,23,42,.05)"} !important; }
        .footer { background-color: ${dark ? "#12161E" : "#F6F8FA"} !important; border-top: 1px solid ${navBorder} !important; }
        .footer-link a { font-size: 14px !important; color: ${dark ? "#C2CBD8" : "#374151"} !important; transition: color 160ms ease !important; }
        .footer-link a:hover { color: ${dark ? "#F07182" : "#9A0E22"} !important; }
        body:has(.ibox-content) .ibox { height: auto !important; margin-bottom: 24px !important; overflow: visible !important; background: transparent !important; }
        body:has(.ibox-content) .ibox-title { height: auto !important; padding: 14px 24px 10px !important; background: transparent !important; border-bottom: 1px solid ${navBorder} !important; }
        body:has(.ibox-content) .ibox-title h5 { float: none !important; border-radius: 8px !important; padding: 0 16px !important; height: 32px !important; line-height: 32px !important; font-size: 14px !important; font-weight: 600 !important; background-color: ${btnBg} !important; margin: 0 !important; }
        body:has(.ibox-content) .ibox-content { height: auto !important; overflow: visible !important; padding: 20px 24px 32px !important; background: transparent !important; }
        body:has(.ibox-content) .ibox-content > .row:first-of-type:has(.card):not(:has(input)) { display: flex !important; flex-wrap: wrap !important; row-gap: 14px !important; margin-bottom: 16px !important; }
        body:has(.ibox-content) .ibox-content > .row:first-of-type:has(.card):not(:has(input)) > [class*="col-"] { flex: 1 1 260px !important; max-width: none !important; }
        body:has(.ibox-content) .ibox-content .row:has(input[type="text"], input[type="search"], input:not([type])):has(button, .btn) { display: flex !important; align-items: center !important; flex-wrap: wrap !important; gap: 10px !important; margin-bottom: 18px !important; }
        body:has(.ibox-content) .ibox-content .row:has(input) > [class*="col-"]:has(> button, > .btn):not(:has(input)) { flex: 0 0 auto !important; width: auto !important; max-width: none !important; padding: 0 !important; }
        body:has(.ibox-content) .ibox-content .row:has(input) > [class*="col-"]:has(input) { flex: 1 1 240px !important; max-width: 480px !important; width: auto !important; padding: 0 !important; }
        body:has(.ibox-content) .ibox-content .row:has(input) input { height: 38px !important; padding: 0 14px !important; font-size: 14px !important; }
        body:has(.ibox-content) .ibox-content .btn, body:has(.ibox-content) .ibox-content button { display: inline-flex !important; align-items: center !important; justify-content: center !important; gap: 6px !important; white-space: nowrap !important; width: auto !important; min-width: max-content !important; min-height: 36px !important; padding: 6px 14px !important; font-size: 13.5px !important; line-height: 1.2 !important; }
        body:has(.ibox-content) .ibox-content .btn + .btn, body:has(.ibox-content) .ibox-content button + button { margin-left: 8px !important; }
        body:has(.ibox-content) .ibox-content .card { margin-bottom: 16px !important; overflow: hidden !important; }
        body:has(.ibox-content) .ibox-content .card-header { padding: 12px 18px !important; border-bottom: 1px solid ${navBorder} !important; }
        body:has(.ibox-content) .ibox-content .card-header .card-title { font-size: 15px !important; font-weight: 600 !important; color: ${dark ? "#F07182" : "#9A0E22"} !important; }
        body:has(.ibox-content) .ibox-content .card-body { padding: 14px 18px !important; }
        body:has(.ibox-content) .ibox-content .table td, body:has(.ibox-content) .ibox-content .table th { padding: 10px 14px !important; }
        body:has(.ibox-content) .footer { position: static !important; clear: both !important; margin-top: 28px !important; padding: 16px 0 !important; }
        .container:has(table, .table, .ibox-content), .container-sm:has(table, .table, .ibox-content), .container-md:has(table, .table, .ibox-content), .container-lg:has(table, .table, .ibox-content), .container-xl:has(table, .table, .ibox-content) { width: 100% !important; max-width: min(1480px, 100%) !important; padding-left: 28px !important; padding-right: 28px !important; margin-left: auto !important; margin-right: auto !important; box-sizing: border-box !important; }
        .row:not(:has(input)) > [class*="col-"]:has(table, .table) { flex: 0 0 100% !important; width: 100% !important; max-width: 100% !important; margin-left: 0 !important; }
        div:has(> table.table), .table-responsive { width: 100% !important; max-width: 100% !important; }
        table.table, .table-responsive > table, .ibox-content table { width: 100% !important; max-width: 100% !important; }
        img, .carousel-inner img, .navbar-brand img, .footer-logo img { filter: none !important; }
        @media (prefers-reduced-motion: reduce) { .btn-pku, .btn, .footer-link a { transition: none !important; } }
      `;
      if (dark) {
        css += `
          .navbar a:not(.btn-pku), .navbar-nav .nav-link { color: #F2F2F2 !important; }
          .card, .card-header, .card-footer, .panel, .table, .list-group-item { background-color: #1F1F1F !important; color: #F2F2F2 !important; border-color: #2C2C2C !important; box-shadow: none !important; }
          .table tr:hover td { background-color: #262626 !important; }
        `;
      }
    } else if (host === "treehole.pku.edu.cn") {
      const gBg = dark ? "#191919" : "#F6F7F9";
      const gCard = dark ? "#1F1F1F" : "#FFFFFF";
      const gHeaderBg = dark ? "#242424" : "#FAFAFB";
      const gHover = dark ? "#262626" : "#F8F9FB";
      const gInsetBg = dark ? "#171717" : "#F3F4F6";
      const gChipBg = dark ? "#262626" : "#F2F4F7";
      const gBorder = dark ? "#2E2E2E" : "#E5E7EB";
      const gDivider = dark ? "#282828" : "#EFEFF2";
      const gText = dark ? "#F2F2F2" : "#141414";
      const gSubText = dark ? "#A8A8A8" : "#595959";
      const gMuted = dark ? "#787878" : "#8C8C8C";
      const gAccent = dark ? "#C8233A" : "#8F001A";
      const gAccentHover = dark ? "#D92B44" : "#A80E2A";
      const gAccentText = dark ? "#E87888" : "#8F001A";
      const gAccentSoft = dark ? "rgba(200,35,58,.15)" : "rgba(143,0,26,.08)";
      const gAccentBorder = dark ? "rgba(232,120,136,.28)" : "rgba(143,0,26,.18)";
      const gShadow = dark ? "0 2px 12px rgba(0,0,0,.24)" : "0 2px 10px rgba(15,23,42,.05)";
      css += `
        .flow-item, .box-item, .sidebar-content, .control-bar { border-radius: 14px !important; }
        .tag, .el-tag, .topic-tag { border-radius: 999px !important; }
        .icon-btn, [class*="icon-btn"], .operate-btn, button, .el-button { border-radius: 10px !important; }
        .backToOldFix { position: fixed !important; right: 26px !important; bottom: 18px !important; top: auto !important; width: 28px !important; opacity: 0.85 !important; transition: opacity .18s ease, transform .18s ease !important; z-index: 6 !important; }
        .backToOldFix:hover { opacity: 1 !important; transform: translateY(-1px) !important; }
        .backToOldFix img { width: 100% !important; height: auto !important; display: block !important; border-radius: 7px !important; box-shadow: 0 4px 12px rgba(0,0,0,.32) !important; }

        /* PKU Treehole Grades (/pc/grades) — Matte Architectural Polish */
        .grades_container { background-color: ${gBg} !important; color: ${gText} !important; padding: 0 24px 56px !important; box-sizing: border-box !important; }
        .grades_container .container_box { max-width: 820px !important; margin: 0 auto !important; padding-top: 20px !important; }
        .grades_container .controller-bar { display: flex !important; justify-content: flex-end !important; align-items: center !important; padding: 0 !important; margin: 0 0 14px !important; }
        .grades_container .controller-bar a { display: inline-flex !important; align-items: center !important; gap: 6px !important; padding: 7px 16px !important; border-radius: 999px !important; font-size: 13.5px !important; font-weight: 500 !important; color: ${gText} !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; text-decoration: none !important; cursor: pointer !important; transition: background-color 150ms ease, border-color 150ms ease, color 150ms ease, transform 150ms ease !important; }
        .grades_container .controller-bar a:hover { background-color: ${gAccentSoft} !important; border-color: ${gAccentBorder} !important; color: ${gAccentText} !important; }
        .grades_container .controller-bar a:active { transform: scale(.98); }
        .grades_container .controller-bar-tip { margin: 0 0 16px !important; padding: 10px 14px !important; border-radius: 10px !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; color: ${gSubText} !important; font-size: 12.5px !important; line-height: 1.55 !important; text-align: left !important; }
        .grades_container .osu-frame { margin: 28px auto 0 !important; padding: 48px 28px !important; border-radius: 16px !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; box-shadow: ${gShadow} !important; color: ${gText} !important; }
        .grades_container .osu-button { width: auto !important; height: auto !important; min-width: 152px !important; margin: 0 0 14px !important; padding: 12px 34px !important; border-radius: 999px !important; font-size: 15px !important; font-weight: 600 !important; letter-spacing: .04em !important; background-color: ${gAccent} !important; color: #FFFFFF !important; border: 1px solid transparent !important; text-shadow: none !important; box-shadow: 0 4px 14px ${dark ? "rgba(200,35,58,.32)" : "rgba(143,0,26,.24)"} !important; transition: background-color 150ms ease, transform 150ms ease, opacity 150ms ease !important; }
        .grades_container .osu-button:hover { background-color: ${gAccentHover} !important; transform: translateY(-1px) !important; }
        .grades_container .osu-button:active { transform: scale(.98) !important; }
        .grades_container .osu-button:disabled { opacity: .6 !important; transform: none !important; }
        .grades_container .osu-text { margin: 0 !important; font-size: 13.5px !important; color: ${gSubText} !important; }
        .grades_container .viewer { font-size: 15px !important; padding-bottom: 24px !important; }
        .grades_container .semester-block { margin: 0 0 18px !important; border-radius: 14px !important; overflow: hidden !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; box-shadow: ${gShadow} !important; }
        .grades_container .semester-block > *:first-child { position: sticky !important; top: 0 !important; z-index: 10 !important; background-color: ${gHeaderBg} !important; border: none !important; border-bottom: 1px solid ${gBorder} !important; }
        .grades_container .semester-block > *:first-child .layout-row { padding: 12px 20px !important; align-items: center !important; color: ${gText} !important; text-shadow: none !important; }
        .grades_container .semester-block > *:first-child .layout-vertical.ml-20 { margin-left: 0 !important; }
        .grades_container .semester-block > *:first-child .layout-vertical.ml-20 .layout-vertical-up { display: inline-flex !important; align-items: center !important; gap: 10px !important; font-size: 14.5px !important; font-weight: 600 !important; letter-spacing: .01em !important; color: ${gText} !important; }
        .grades_container .semester-block > *:first-child .layout-vertical.ml-20 .layout-vertical-up::before { content: "" !important; width: 3.5px !important; height: 15px !important; border-radius: 999px !important; background-color: ${gAccent} !important; flex-shrink: 0 !important; }
        .grades_container .semester-block > *:first-child .layout-row-right { flex: 0 0 auto !important; }
        .grades_container .semester-block > *:first-child .layout-vertical.mr-20 { margin-right: 0 !important; }
        .grades_container .semester-block > *:first-child .layout-row-right .layout-vertical-up:not(:empty) { padding: 3px 10px !important; border-radius: 999px !important; font-size: 13px !important; font-weight: 600 !important; font-variant-numeric: tabular-nums !important; color: ${gAccentText} !important; background-color: ${gAccentSoft} !important; border: 1px solid ${gAccentBorder} !important; }
        .grades_container .semester-block > *:not(:first-child) { margin: 0 !important; background-color: transparent !important; border: none !important; border-bottom: 1px solid ${gDivider} !important; transition: background-color 140ms ease !important; }
        .grades_container .semester-block > .course-row:last-child { border-bottom: none !important; }
        .grades_container .course-row:hover { background-color: ${gHover} !important; }
        .grades_container .course-row > .layout-row { padding: 15px 20px !important; gap: 16px !important; align-items: flex-start !important; cursor: pointer !important; color: ${gText} !important; text-shadow: none !important; }
        .grades_container .course-row .layout-row-left { flex: 0 0 50px !important; width: 50px !important; margin-top: 0 !important; padding: 6px 4px !important; border-radius: 10px !important; background-color: ${gInsetBg} !important; border: 1px solid ${gDivider} !important; text-align: center !important; box-sizing: border-box !important; }
        .grades_container .course-row .layout-row-left .layout-vertical-up { font-size: 16px !important; font-weight: 700 !important; line-height: 1.2 !important; font-variant-numeric: tabular-nums !important; color: ${gText} !important; }
        .grades_container .course-row .layout-row-left .layout-vertical-down { font-size: 11px !important; margin-top: 2px !important; line-height: 1.2 !important; color: ${gMuted} !important; }
        .grades_container .course-row .layout-row-middle { min-width: 0 !important; padding-top: 1px !important; }
        .grades_container .course-row .layout-row-middle .layout-vertical-up { font-size: 15.5px !important; font-weight: 600 !important; line-height: 1.4 !important; color: ${gText} !important; }
        .grades_container .course-row .layout-row-middle .layout-vertical-down { display: inline-block !important; margin-top: 6px !important; padding: 2px 9px !important; border-radius: 6px !important; font-size: 12px !important; font-weight: 500 !important; line-height: 1.5 !important; color: ${gSubText} !important; background-color: ${gChipBg} !important; border: 1px solid ${gDivider} !important; }
        .grades_container .course-row .layout-vertical-extra { margin-top: 12px !important; padding: 12px 14px !important; border-radius: 10px !important; background-color: ${gInsetBg} !important; border: 1px solid ${gDivider} !important; font-size: 12.5px !important; line-height: 1.65 !important; color: ${gSubText} !important; }
        .grades_container .course-row .layout-vertical-extra.layout-vertical-extra-show { max-height: none !important; overflow: visible !important; }
        .grades_container .course-row .layout-vertical-extra > div { display: grid !important; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)) !important; gap: 6px 18px !important; }
        .grades_container .course-row .layout-vertical-extra p { margin: 0 !important; padding: 2px 0 !important; display: flex !important; align-items: baseline !important; gap: 4px !important; word-break: break-word !important; }
        .grades_container .course-row .layout-vertical-extra b { flex: 0 0 auto !important; font-weight: 500 !important; color: ${gMuted} !important; }
        .grades_container .course-row .layout-vertical-extra span { color: ${gText} !important; font-variant-numeric: tabular-nums !important; }
        .grades_container .course-row .layout-vertical-extra a { color: ${gAccentText} !important; text-decoration: none !important; }
        .grades_container .course-row .layout-row-right { flex: 0 0 auto !important; min-width: 64px !important; display: flex !important; justify-content: flex-end !important; align-items: center !important; padding-top: 2px !important; }
        .grades_container .course-row .layout-row-right .layout-vertical-up { display: inline-flex !important; align-items: center !important; justify-content: center !important; min-width: 54px !important; padding: 5px 12px !important; border-radius: 9px !important; font-size: 15px !important; font-weight: 700 !important; font-variant-numeric: tabular-nums !important; white-space: nowrap !important; color: ${gAccentText} !important; background-color: ${gAccentSoft} !important; border: 1px solid ${gAccentBorder} !important; }
        .grades_container .semester-block-bottom { margin-top: 18px !important; border-radius: 14px !important; overflow: hidden !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; box-shadow: ${gShadow} !important; }
        .grades_container .semester-block-row { padding: 15px 22px !important; background-color: transparent !important; color: ${gText} !important; border: none !important; border-bottom: 1px solid ${gDivider} !important; }
        .grades_container .semester-block-row:first-of-type { border-top: none !important; }
        .grades_container .semester-block-row:last-of-type { border-bottom: none !important; }
        .grades_container .semester-block-row .block-row-label:first-child { font-size: 14.5px !important; font-weight: 500 !important; color: ${gSubText} !important; }
        .grades_container .semester-block-row .block-row-label:last-child { font-size: 20px !important; font-weight: 700 !important; font-variant-numeric: tabular-nums !important; color: ${gAccentText} !important; }
        .grades_container .footer { margin: 20px 0 0 !important; padding-bottom: 24px !important; opacity: 1 !important; }
        .grades_container .desTips { max-width: 100% !important; padding: 14px 18px !important; border-radius: 12px !important; background-color: ${gCard} !important; border: 1px solid ${gBorder} !important; font-size: 13px !important; line-height: 1.7 !important; color: ${gSubText} !important; }
      `;
      if (dark && !window.location.pathname.startsWith("/web")) {
        css += `
          html.root-dark-mode .flow-item, html.root-dark-mode .box-item { border-color: rgba(255,255,255,.08) !important; }
        `;
      }
      // Legacy /web/ fallback when user clicks "回到旧版" (modern /ch/web/ uses native root-dark-mode)
      if (dark && window.location.pathname.startsWith("/web")) {
        css += `
          .box, .box-item, .flow-item, .sidebar, .sidebar-content, .control-bar { background-color: rgba(28,30,36,.92) !important; color: #E6EDF3 !important; border-color: rgba(255,255,255,.08) !important; }
          .box-content, .box-header, .flow-item-row, .reply-text { color: #E6EDF3 !important; }
          input, textarea { background-color: #14181F !important; color: #E6EDF3 !important; border-color: rgba(255,255,255,.14) !important; }
          input::placeholder, textarea::placeholder { color: #9AA4B5 !important; }
        `;
      }
      if (dark) {
        css += `
          .el-backtop,.back-top,.back-to-top,.float-btn,.floating-btn,.float-button { background-color: #252C39 !important; background-image: none !important; color: #ECEFF4 !important; border: 1px solid rgba(255,255,255,.14) !important; box-shadow: 0 6px 20px rgba(0,0,0,.4) !important; }
          .el-backtop:hover,.back-top:hover,.float-btn:hover,.floating-btn:hover { color: #FFFFFF !important; background-color: #323B4C !important; }
        `;
      }
    }

    if (dark && !isTreeholeHost && !(isPkuArtNativeHost && currentPkuArtEnabled) && host !== "www.lib.pku.edu.cn" && !host.endsWith(".lib.pku.edu.cn")) {
      css += `
        input:not([type=submit]):not([type=button]):not([type=image]):not([type=checkbox]):not([type=radio]):not([type=file]),select,textarea,.el-input__inner,.el-textarea__inner { background-color: #141922 !important; color: #ECEFF4 !important; border: 1px solid rgba(255,255,255,.16) !important; }
        input::placeholder,textarea::placeholder { color: #8E98AA !important; opacity: 1 !important; }
        .el-select-dropdown,.el-dropdown-menu,.el-popover,.el-popper,.el-dialog,.el-message-box,.el-picker-panel,.modal-content,.ant-select-dropdown { background-color: #1B2029 !important; color: #ECEFF4 !important; border: 1px solid rgba(255,255,255,.12) !important; border-radius: 12px !important; }
        .el-select-dropdown__item,.el-dropdown-menu__item,.el-dialog__title,.el-dialog__body,.modal-title,.modal-body { color: #ECEFF4 !important; }
        .el-select-dropdown__item.hover,.el-select-dropdown__item:hover,.el-dropdown-menu__item:hover { background-color: #252C39 !important; }
      `;
    }
    return css;
  };

  const applyPolishCss = () => {
    const root = document.documentElement || document.head;
    if (!root) return;
    let style = document.getElementById(POLISH_STYLE_ID);
    if (!style) {
      style = document.createElement("style");
      style.id = POLISH_STYLE_ID;
    }
    style.textContent = buildPolishCss();
    // Append at tail of <html> so Blackboard modal fixes stay above PKU-Art styles
    root.appendChild(style);
  };

  // 3. Instant 0ms Live Theme Sync Bridge (Single Source of Truth)
  window.__pkuDesktopSyncTheme = (theme, webDarkSync, pkuArtEnabled) => {
    currentTheme = theme === "dark" ? "dark" : "light";
    currentWebDarkSync = Boolean(webDarkSync);
    currentPkuArtEnabled = Boolean(pkuArtEnabled);
    const dark = effectiveDark();

    if (isPkuArtNativeHost && currentPkuArtEnabled) {
      if (typeof window.__pkuDesktopArtApplyTheme === "function") {
        window.__pkuDesktopArtApplyTheme(dark);
      } else if (document.documentElement) {
        document.documentElement.classList.toggle("pku-art-dark", dark);
        document.documentElement.classList.toggle("pku-art-light", !dark);
      }
    }

    if (isTreeholeHost) {
      const mode = effectiveMode();
      try {
        window.localStorage.setItem("pku-theme", mode);
      } catch (_err) {}
      if (document.documentElement) {
        document.documentElement.classList.toggle("root-dark-mode", dark);
      }
      if (document.body) {
        document.body.style.setProperty("--theme_bgc_color", dark ? "rgba(31,31,31,.8)" : "hsla(0,0%,100%,1)");
        document.body.style.setProperty("--theme_font_color", dark ? "#ededed" : "#000");
      }
    }

    applyPolishCss();
    window.__pkuDesktopRemoveAntiFlash();
  };

  const onReady = () => {
    applyPolishCss();
    if (!isPkuArtNativeHost || !currentPkuArtEnabled) {
      const hasBodyText = Boolean(document.body && (document.body.innerText || "").trim().length > 0);
      if (hasBodyText) {
        setTimeout(window.__pkuDesktopRemoveAntiFlash, 60);
      } else {
        // Keep dark anti-flash active across empty JS redirect stubs (e.g. window.location.href=...)
        window.addEventListener("load", () => setTimeout(window.__pkuDesktopRemoveAntiFlash, 60), { once: true });
        setTimeout(window.__pkuDesktopRemoveAntiFlash, 1200);
      }
    }
  };

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", onReady, { once: true });
  } else {
    onReady();
  }
})();
""";
    }

    public static string BuildLiveThemeSyncJs(string theme, bool webDarkSync, bool pkuArtEnabled)
    {
        var themeJson = JsonSerializer.Serialize(theme == "dark" ? "dark" : "light");
        var webSync = webDarkSync ? "true" : "false";
        var artEnabled = pkuArtEnabled ? "true" : "false";
        return $"if (typeof window.__pkuDesktopSyncTheme === 'function') window.__pkuDesktopSyncTheme({themeJson}, {webSync}, {artEnabled});";
    }

    public static string BuildAutofillJs(string username, string password, bool autoSubmit, bool force = false, bool iaaaOnly = false)
    {
        var userJson = JsonSerializer.Serialize(username);
        var passJson = JsonSerializer.Serialize(password);
        var submitFlag = autoSubmit ? "true" : "false";
        var forceFlag = force ? "true" : "false";
        var allowedHostsJs = iaaaOnly
            ? "[\"iaaa.pku.edu.cn\"]"
            : "[\"iaaa.pku.edu.cn\", \"its.pku.edu.cn\", \"mail.pku.edu.cn\"]";

        return $$"""
(() => {
  if (location.protocol !== "https:") return JSON.stringify({ status: "blocked_host" });
  const allowedAutofillHosts = {{allowedHostsJs}};
  if (!allowedAutofillHosts.includes((location.hostname || "").toLowerCase())) {
    return JSON.stringify({ status: "blocked_host" });
  }

  const username = {{userJson}};
  const password = {{passJson}};
  const autoSubmit = {{submitFlag}};
  const forceRun = {{forceFlag}};

  const isVisible = (el) => {
    if (!el) return false;
    const style = window.getComputedStyle(el);
    if (style.display === "none" || style.visibility === "hidden" || style.opacity === "0") {
      return false;
    }
    const rect = el.getBoundingClientRect();
    return rect.width > 0 && rect.height > 0;
  };

  const setNativeValue = (el, value) => {
    const proto = Object.getPrototypeOf(el);
    const descriptor = Object.getOwnPropertyDescriptor(proto, "value");
    if (descriptor && descriptor.set) {
      descriptor.set.call(el, value);
    } else {
      el.value = value;
    }
    el.dispatchEvent(new Event("input", { bubbles: true }));
    el.dispatchEvent(new Event("change", { bubbles: true }));
    el.dispatchEvent(new Event("blur", { bubbles: true }));
  };

  if (!forceRun) {
    const errorSelectors = ["#msg", ".error-msg", ".login-error", ".alert-danger", "[id*='err']"];
    for (const sel of errorSelectors) {
      for (const node of document.querySelectorAll(sel)) {
        if (!isVisible(node)) continue;
        const text = (node.innerText || node.textContent || "").trim();
        if (text && /(错误|失败|无效|冻结|锁定|不正确|超时|expired|invalid|error|fail)/i.test(text)) {
          return JSON.stringify({ status: "error_shown", detail: text.slice(0, 120) });
        }
      }
    }
  }

  const findVisible = (selectors) => {
    for (const sel of selectors) {
      for (const el of document.querySelectorAll(sel)) {
        if (isVisible(el) && !el.disabled && !el.readOnly) return el;
      }
    }
    return null;
  };

  const userInput = findVisible(["#user_name", "input[name='userName']", "input[name='username']", "input[name='uid']", "input[name='user']", "input[id='user']"]);
  const passInput = findVisible(["#password", "input[name='password']", "input[type='password']"]);
  if (!userInput || !passInput) {
    return JSON.stringify({ status: "no_form", detail: "未检测到登录输入框" });
  }

  setNativeValue(userInput, username);
  setNativeValue(passInput, password);

  const verifyInput = findVisible([
    "#sms_code", "#otp_code", "#valid_code", "#code",
    "input[name*='sms']", "input[name*='otp']", "input[name*='code']",
    "input[name*='captcha']", "input[id*='captcha']", "input[id*='verify']",
    "input[placeholder*='验证码']", "input[placeholder*='动态']"
  ]);
  if (verifyInput && verifyInput !== userInput && verifyInput !== passInput) {
    verifyInput.focus();
    return JSON.stringify({ status: "needs_verification", detail: "已填充账号密码，请手动完成验证码或二次认证" });
  }

  if (!autoSubmit) {
    return JSON.stringify({ status: "filled_only", detail: "已自动填充账号与密码" });
  }

  const form = passInput.closest("form");
  if (form) {
    const rawAction = (form.getAttribute("action") || "").trim();
    const action = rawAction || (form.action || "");
    if (action) {
      try {
        const target = new URL(action, window.location.href);
        const targetHost = (target.hostname || "").toLowerCase();
        const isTrustedPkuHost = targetHost === "pku.edu.cn" || targetHost.endsWith(".pku.edu.cn");
        if (target.protocol !== "https:" || !isTrustedPkuHost) {
          return JSON.stringify({ status: "filled_only", detail: "表单提交目标非可信 HTTPS 域，已仅填充账号密码" });
        }
      } catch (_err) {
        return JSON.stringify({ status: "filled_only", detail: "无法校验表单提交地址，已仅填充账号密码" });
      }
    }
  }

  const submitBtn = findVisible(["#logon_button", "input[type='submit']", "button[type='submit']", "button.logon-btn", "a#logon_button"]);
  if (submitBtn) {
    setTimeout(() => submitBtn.click(), 120);
    return JSON.stringify({ status: "submitted", detail: "已自动填充并触发登录" });
  }

  if (typeof window.oauthLogon === "function") {
    setTimeout(() => window.oauthLogon(), 120);
    return JSON.stringify({ status: "submitted", detail: "已自动填充并调用登录" });
  }

  if (form) {
    setTimeout(() => {
      if (typeof form.requestSubmit === "function") {
        form.requestSubmit();
      } else {
        form.submit();
      }
    }, 120);
    return JSON.stringify({ status: "submitted", detail: "已自动填充并提交表单" });
  }

  return JSON.stringify({ status: "filled_only", detail: "已填充账号密码，请手动点击登录" });
})();
""";
    }

    public static string BuildPortalHelperJs(bool autoClickLogin)
    {
        var clickFlag = autoClickLogin ? "true" : "false";
        return $$"""
(() => {
  const autoClickLogin = {{clickFlag}};
  const isVisible = (el) => {
    if (!el) return false;
    const style = window.getComputedStyle(el);
    if (style.display === "none" || style.visibility === "hidden" || style.opacity === "0") {
      return false;
    }
    const rect = el.getBoundingClientRect();
    return rect.width > 0 && rect.height > 0;
  };

  const clickables = Array.from(document.querySelectorAll("a, button, span, li"));

  const switchZhEl = clickables.find((el) => {
    if (!isVisible(el)) return false;
    const t = (el.innerText || el.textContent || "").trim();
    return t === "中文" && el.getBoundingClientRect().top < 120;
  });
  if (switchZhEl && !sessionStorage.getItem("__pku_desktop_switched_zh")) {
    sessionStorage.setItem("__pku_desktop_switched_zh", "1");
    switchZhEl.click();
    return JSON.stringify({ status: "switched_zh" });
  }

  const logoutEl = clickables.find((el) => {
    if (!isVisible(el)) return false;
    const t = (el.innerText || el.textContent || "").trim();
    return t === "退出" || t === "[退出]" || t.endsWith("[退出]") || t === "Logout" || t === "[Logout]" || t.endsWith("[Logout]");
  });

  if (logoutEl) {
    const hash = (window.location.hash || "").trim();
    const isPortalRoot = window.location.pathname.includes("/portal2017");
    if (isPortalRoot && (hash === "" || hash === "#" || hash === "#/" || hash.startsWith("#/index"))) {
      window.location.hash = "#/bizCenter";
      return JSON.stringify({ status: "navigated_biz_center" });
    }
    return JSON.stringify({ status: "already_logged_in" });
  }

  const loginEl = clickables.find((el) => {
    if (!isVisible(el)) return false;
    const t = (el.innerText || el.textContent || "").trim();
    const href = (el.getAttribute && el.getAttribute("href")) || "";
    return t === "请登录" || t === "登录" || t.includes("请登录") || t === "Login" || t === "Sign in"
      || href.includes("iaaa.pku.edu.cn") || href.includes("ssoLogin");
  });

  if (loginEl) {
    if (autoClickLogin) {
      loginEl.click();
      return JSON.stringify({ status: "clicked_login" });
    }
    return JSON.stringify({ status: "login_button_found" });
  }

  return JSON.stringify({ status: "waiting" });
})();
""";
    }
}
