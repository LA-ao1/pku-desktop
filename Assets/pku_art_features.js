/*
 * PKU Desktop Native PKU-Art Engine — Stage 2 (DOM & Download Enhancements)
 * Derived from PKU-Art v2.6.27 by Arthals (https://github.com/zhuozhiyongde/PKU-Art, GPL-3.0).
 * Adapted for PKU Desktop WebView2:
 *  - Decoupled from CSS injection so DOM logic never delays first paint.
 *  - Removed redundant webpage theme toggle button, ThemeManager, and favicon replacer.
 *  - Native WebView2 download & clipboard bridges with proper onload/abort semantics.
 *  - Hooks onlineroomse XHR early at DocumentCreated; mounts all other DOM enhancements at DOMContentLoaded.
 */
(() => {
  "use strict";
  if (window.__pkuDesktopArtFeaturesInit) return;

  const host = (window.location.hostname || "").toLowerCase();
  if (
    host !== "course.pku.edu.cn" &&
    host !== "elective.pku.edu.cn" &&
    host !== "iaaa.pku.edu.cn" &&
    host !== "onlineroomse.pku.edu.cn"
  ) {
    return;
  }
  window.__pkuDesktopArtFeaturesInit = true;

  // Lazy factory: V8 skips compiling feature implementations on non-PKU-Art origins.
  function runPkuArtFeatures() {
    const _GM_setClipboard = (text) => {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(String(text)).catch(() => {});
      }
    };

    const _GM_download = (arg1, arg2) => {
      const opts = typeof arg1 === "string" ? { url: arg1, name: arg2 || "" } : (arg1 || {});
      const url = opts.url || "";
      const name = opts.name || "";
      let aborted = false;

      if (!url) {
        if (typeof opts.onerror === "function") {
          setTimeout(() => opts.onerror({ error: "Empty download URL" }), 0);
        }
        return { abort() { aborted = true; } };
      }

      try {
        const a = document.createElement("a");
        a.href = url;
        if (name) a.download = name;
        a.rel = "noopener";
        a.style.display = "none";
        (document.body || document.documentElement).appendChild(a);
        a.click();
        a.remove();
        if (typeof opts.onload === "function") {
          setTimeout(() => {
            if (!aborted) opts.onload();
          }, 80);
        }
      } catch (err) {
        if (typeof opts.onerror === "function") {
          setTimeout(() => opts.onerror({ error: String(err) }), 0);
        }
      }

      return { abort() { aborted = true; } };
    };

    const downloadIcon = `<svg xmlns="http://www.w3.org/2000/svg" class="PKU-Art i-download" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none"><path d="m12.593 23.258l-.011.002l-.071.035l-.02.004l-.014-.004l-.071-.035q-.016-.005-.024.005l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.017-.018m.265-.113l-.013.002l-.185.093l-.01.01l-.003.011l.018.43l.005.012l.008.007l.201.093q.019.005.029-.008l.004-.014l-.034-.614q-.005-.018-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.004-.011l.017-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="M20 15a1 1 0 0 1 1 1v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4a1 1 0 1 1 2 0v4h14v-4a1 1 0 0 1 1-1M12 2a1 1 0 0 1 1 1v10.243l2.536-2.536a1 1 0 1 1 1.414 1.414l-4.066 4.066a1.25 1.25 0 0 1-1.768 0L7.05 12.121a1 1 0 1 1 1.414-1.414L11 13.243V3a1 1 0 0 1 1-1"/></g></svg>`;
    const linkIcon = `<svg xmlns="http://www.w3.org/2000/svg" class="PKU-Art i-link" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none" fill-rule="evenodd"><path d="m12.594 23.258l-.012.002l-.071.035l-.02.004l-.014-.004l-.071-.036q-.016-.004-.024.006l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.016-.018m.264-.113l-.014.002l-.184.093l-.01.01l-.003.011l.018.43l.005.012l.008.008l.201.092q.019.005.029-.008l.004-.014l-.034-.614q-.005-.019-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.003-.011l.018-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="M1 10a5 5 0 0 1 5-5h6a5 5 0 0 1 0 10a1 1 0 1 1 0-2a3 3 0 1 0 0-6H6a3 3 0 0 0-.75 5.906a1 1 0 0 1-.5 1.936A5 5 0 0 1 1 10m11 1a3 3 0 1 0 0 6h6a3 3 0 0 0 .75-5.905a1 1 0 0 1 .5-1.937A5.002 5.002 0 0 1 18 19h-6a5 5 0 0 1 0-10a1 1 0 1 1 0 2"/></g></svg>`;
    const refreshIcon = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none"><path d="m12.594 23.258l-.012.002l-.071.035l-.02.004l-.014-.004l-.071-.036q-.016-.004-.024.006l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.016-.018m.264-.113l-.014.002l-.184.093l-.01.01l-.003.011l.018.43l.005.012l.008.008l.201.092q.019.005.029-.008l.004-.014l-.034-.614q-.005-.019-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.003-.011l.018-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="M20 9a1 1 0 0 1 1 1v1a8 8 0 0 1-8 8H9.414l.793.793a1 1 0 0 1-1.414 1.414l-2.496-2.496a1 1 0 0 1-.287-.567L6 17.991a1 1 0 0 1 .237-.638l.056-.06l2.5-2.5a1 1 0 0 1 1.414 1.414L9.414 17H13a6 6 0 0 0 6-6v-1a1 1 0 0 1 1-1m-4.793-6.207l2.5 2.5a1 1 0 0 1 0 1.414l-2.5 2.5a1 1 0 1 1-1.414-1.414L14.586 7H11a6 6 0 0 0-6 6v1a1 1 0 1 1-2 0v-1a8 8 0 0 1 8-8h3.586l-.793-.793a1 1 0 0 1 1.414-1.414"/></g></svg>`;
    const closeIcon = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none" fill-rule="evenodd"><path d="m12.593 23.258l-.011.002l-.071.035l-.02.004l-.014-.004l-.071-.035q-.016-.005-.024.005l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.017-.018m.265-.113l-.013.002l-.185.093l-.01.01l-.003.011l.018.43l.005.012l.008.007l.201.093q.019.005.029-.008l.004-.014l-.034-.614q-.005-.018-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.004-.011l.017-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="m12 13.414l5.657 5.657a1 1 0 0 0 1.414-1.414L13.414 12l5.657-5.657a1 1 0 0 0-1.414-1.414L12 10.586L6.343 4.929A1 1 0 0 0 4.93 6.343L10.586 12l-5.657 5.657a1 1 0 1 0 1.414 1.414z"/></g></svg>`;
    const validIcon = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none" fill-rule="evenodd"><path d="m12.593 23.258l-.011.002l-.071.035l-.02.004l-.014-.004l-.071-.035q-.016-.005-.024.005l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.017-.018m.265-.113l-.013.002l-.185.093l-.01.01l-.003.011l.018.43l.005.012l.008.007l.201.093q.019.005.029-.008l.004-.014l-.034-.614q-.005-.018-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.004-.011l.017-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="M21.192 5.465a1 1 0 0 1 0 1.414L9.95 18.122a1.1 1.1 0 0 1-1.556 0l-5.586-5.586a1 1 0 1 1 1.415-1.415l4.95 4.95L19.777 5.465a1 1 0 0 1 1.414 0Z"/></g></svg>`;
    const invalidIcon = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 24 24"><!-- Icon from MingCute Icon by MingCute Design - https://github.com/Richard9394/MingCute/blob/main/LICENSE --><g fill="none" fill-rule="evenodd"><path d="m12.593 23.258l-.011.002l-.071.035l-.02.004l-.014-.004l-.071-.035q-.016-.005-.024.005l-.004.01l-.017.428l.005.02l.01.013l.104.074l.015.004l.012-.004l.104-.074l.012-.016l.004-.017l-.017-.427q-.004-.016-.017-.018m.265-.113l-.013.002l-.185.093l-.01.01l-.003.011l.018.43l.005.012l.008.007l.201.093q.019.005.029-.008l.004-.014l-.034-.614q-.005-.018-.02-.022m-.715.002a.02.02 0 0 0-.027.006l-.006.014l-.034.614q.001.018.017.024l.015-.002l.201-.093l.01-.008l.004-.011l.017-.43l-.003-.012l-.01-.01z"/><path fill="currentColor" d="m12 13.414l5.657 5.657a1 1 0 0 0 1.414-1.414L13.414 12l5.657-5.657a1 1 0 0 0-1.414-1.414L12 10.586L6.343 4.929A1 1 0 0 0 4.93 6.343L10.586 12l-5.657 5.657a1 1 0 1 0 1.414 1.414z"/></g></svg>`;
    function initializeLogoNavigation() {
      if (!/^https:\/\/course\.pku\.edu\.cn\/|^https:\/\/elective\.pku\.edu\.cn\//.test(window.location.href)) {
        return;
      }
      const isElectivePage = /^https:\/\/elective\.pku\.edu\.cn\//.test(window.location.href);
      const isGoNestedPage = /goNested\.do/.test(window.location.href);
      const isWorkPage = /(ElectiveWorkController\.jpf|election\.jsp|electCourse\.do|cancelCourse\.do)/.test(
        window.location.href
      );
      const homeURL = isElectivePage ? "https://elective.pku.edu.cn/elective2008/edu/pku/stu/elective/controller/help/HelpController.jpf" : "https://course.pku.edu.cn";
      const getElement = () => {
        if (isGoNestedPage) {
          return document.body;
        }
        if (isWorkPage) {
          return document.querySelector("body > #scopeOneSpan > table:first-of-type td");
        }
        if (isElectivePage) {
          return document.querySelector("body > table:first-of-type td");
        }
        return document.getElementById("globalNavPageNavArea");
      };
      console.log(
        "[PKU Art] initializeLogoNavigation() has been used at " + ( new Date()).toLocaleString() + ", isElectivePage: " + isElectivePage + ", isGoNestedPage: " + isGoNestedPage + ", isWorkPage: " + isWorkPage
      );
      const handleLogoClick = (event) => {
        const navArea = event.currentTarget;
        const clickOffsetX = event.clientX - navArea.getBoundingClientRect().left;
        const clickOffsetY = event.clientY - navArea.getBoundingClientRect().top;
        if (clickOffsetX <= 150 && clickOffsetY <= 60) {
          window.location.href = homeURL;
        }
      };
      const bindLogoNavigation = () => {
        const element = getElement();
        if (element && !element.dataset.pkuArtLogoBound) {
          element.addEventListener("click", handleLogoClick);
          element.dataset.pkuArtLogoBound = "true";
        }
      };
      bindLogoNavigation();
      document.addEventListener("DOMContentLoaded", bindLogoNavigation);
    }
    function ensureSidebarVisible() {
      if (!/^https:\/\/course\.pku\.edu\.cn\//.test(window.location.href)) {
        return;
      }
      let clickAttempts = 0;
      const forceUncollapseStyles = () => {
        const selectors = [
          "#navigationPane",
          "#menuWrap",
          "#menuWrap > .menuWrap-inner",
          "#courseMenuPalette",
          "#courseMenuPalette_contents",
          "#courseMenuPalette .navPaletteContent"
        ];
        for (const sel of selectors) {
          const el = document.querySelector(sel);
          if (!el) continue;
          if (el.style.display === "none") el.style.display = "block";
          if (el.style.visibility === "hidden") el.style.visibility = "visible";
          if (el.style.opacity === "0") el.style.opacity = "1";
          if (el.style.height === "0px") el.style.height = "auto";
        }
      };
      const resetNavigationPane = () => {
        const navigationPane = document.getElementById("navigationPane");
        if (navigationPane && navigationPane.classList.contains("navcollapsed")) {
          if (clickAttempts < 3) {
            const puller = document.getElementById("menuPuller");
            if (puller) {
              clickAttempts += 1;
              puller.click();
              console.log("[PKU Art] sidebar reseted by auto click at " + (new Date()).toLocaleString());
            }
          }
          navigationPane.classList.remove("navcollapsed");
        }
        forceUncollapseStyles();
      };
      resetNavigationPane();
      window.addEventListener("load", resetNavigationPane, { once: true });
      window.addEventListener("resize", resetNavigationPane);
      setTimeout(resetNavigationPane, 150);
      setTimeout(resetNavigationPane, 500);
      setTimeout(resetNavigationPane, 1200);
      const navPane = document.getElementById("navigationPane");
      if (navPane) {
        let scheduled = false;
        const navObserver = new MutationObserver(() => {
          if (scheduled) return;
          scheduled = true;
          requestAnimationFrame(() => {
            scheduled = false;
            if (navPane.classList.contains("navcollapsed")) {
              resetNavigationPane();
            } else {
              forceUncollapseStyles();
            }
          });
        });
        navObserver.observe(navPane, { attributes: true, attributeFilter: ["class", "style"] });
      }
    }
    function removeCourseSerialNumbers() {
      const url = window.location.href;
      const isPortalPage = /^https:\/\/course\.pku\.edu\.cn\/webapps\/?$|^https:\/\/course\.pku\.edu\.cn\/webapps\/portal\/\S*$/.test(url);
      const isAlertsStreamPage = /^https:\/\/course\.pku\.edu\.cn\/webapps\/streamViewer\/streamViewer\S*streamName=alerts\S*$/.test(url);
      if (isPortalPage) {
        const stripPortalSerials = () => {
          const courseLinks = document.querySelectorAll(
            ".containerPortal > div:not(:first-child) .portlet .portletList-img > li > a"
          );
          courseLinks.forEach((courseLink) => {
            courseLink.innerHTML = courseLink.innerHTML.replace(/^.*?: /, "").replace(/\(\d+-\d+学年第\d学期.*?\)/, "");
          });
          console.log("[PKU Art] course serial deleted: " + courseLinks.length + " courses");
        };
        stripPortalSerials();
        document.addEventListener("DOMContentLoaded", stripPortalSerials);
      }
      if (isAlertsStreamPage) {
        let alertCleanupTimer;
        const stripAlertSerials = () => {
          const courseLinks = document.querySelectorAll("#streamHeader_alerts a");
          courseLinks.forEach((courseLink) => {
            courseLink.innerHTML = courseLink.innerHTML.replace(/\(\d+-\d+学年第\d学期\)/, "");
          });
          if (courseLinks.length !== 0 && alertCleanupTimer) {
            clearInterval(alertCleanupTimer);
          }
        };
        stripAlertSerials();
        alertCleanupTimer = setInterval(() => {
          const courseLinks = document.querySelectorAll("#streamHeader_alerts a");
          if (courseLinks.length !== 0) {
            stripAlertSerials();
          }
        }, 50);
      }
      const removeContextMenuSerials = () => {
        const contextMenuOpenLink = document.querySelector("#breadcrumbs .coursePath .courseArrow a");
        const doRemoveContextMenuSerials = () => {
          contextMenuOpenLink.removeEventListener("mouseover", doRemoveContextMenuSerials);
          contextMenuOpenLink.removeEventListener("click", doRemoveContextMenuSerials);
          const waitForContextMenuReadyInterval = setInterval(() => {
            console.log("[PKU Art] Waiting for context menu ready...");
            if (contextMenuOpenLink.savedDiv.querySelector('li[id^="最近访问"]')) {
              clearInterval(waitForContextMenuReadyInterval);
              contextMenuOpenLink.savedDiv.innerHTML = contextMenuOpenLink.savedDiv.innerHTML.replace(
                /\(\d+-\d+学年第\d学期\)/g,
                ""
              );
              const emptyMenu = contextMenuOpenLink.savedDiv.querySelector(
                'ul[role="presentation"]:has(.contextmenu_empty)'
              );
              if (emptyMenu) {
                contextMenuOpenLink.savedDiv.removeChild(emptyMenu);
                console.log("[PKU Art] Removed empty context menu");
              }
            }
          }, 100);
        };
        if (contextMenuOpenLink) {
          contextMenuOpenLink.addEventListener("mouseover", doRemoveContextMenuSerials);
          contextMenuOpenLink.addEventListener("click", doRemoveContextMenuSerials);
          contextMenuOpenLink.addEventListener("click", registerCloseContextMenuOnPage);
        }
      };
      if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", removeContextMenuSerials);
      } else {
        removeContextMenuSerials();
      }
    }
    const HLS_TEMP_FILE_PREFIX = "pku-art-hls-";
    function parseHlsAttributes(line) {
      const attributes = {};
      const content = line.slice(line.indexOf(":") + 1);
      const pattern = /([A-Z0-9-]+)=("[^"]*"|[^,]*)/g;
      let match;
      while (match = pattern.exec(content)) {
        const value = match[2];
        attributes[match[1]] = value.startsWith('"') ? value.slice(1, -1) : value;
      }
      return attributes;
    }
    function parseHlsIv(value) {
      const normalized = value.replace(/^0x/i, "").padStart(32, "0");
      if (!/^[0-9a-f]{32}$/i.test(normalized)) {
        throw new Error(`不支持的 HLS IV：${value}`);
      }
      return new Uint8Array(normalized.match(/.{2}/g).map((byte) => Number.parseInt(byte, 16)));
    }
    function createHlsSequenceIv(sequence) {
      const iv = new Uint8Array(16);
      let value = BigInt(sequence);
      for (let index = iv.length - 1; index >= 0; index -= 1) {
        iv[index] = Number(value & 0xffn);
        value >>= 8n;
      }
      return iv;
    }
    function waitWithAbort(delay, signal) {
      return new Promise((resolve, reject) => {
        if (signal == null ? void 0 : signal.aborted) {
          reject(signal.reason || new DOMException("下载已取消", "AbortError"));
          return;
        }
        const onAbort = () => {
          clearTimeout(timer);
          reject(signal.reason || new DOMException("下载已取消", "AbortError"));
        };
        const timer = setTimeout(() => {
          signal == null ? void 0 : signal.removeEventListener("abort", onAbort);
          resolve();
        }, delay);
        signal == null ? void 0 : signal.addEventListener("abort", onAbort, { once: true });
      });
    }
    async function fetchHlsResource(url, signal, responseType = "arrayBuffer", options = {}) {
      const {
        maxAttempts = 8,
        omitCredentialsAfterFailure = false,
        maxRetryDelay = 3e4,
        requestTimeout = 45e3,
        onRetry = null
      } = options;
      let lastError;
      for (let attempt = 1; attempt <= maxAttempts; attempt += 1) {
        if (signal == null ? void 0 : signal.aborted) {
          throw signal.reason || new DOMException("下载已取消", "AbortError");
        }
        const attemptController = new AbortController();
        const forwardAbort = () => attemptController.abort(signal.reason);
        signal == null ? void 0 : signal.addEventListener("abort", forwardAbort, { once: true });
        const timeout = setTimeout(
          () => attemptController.abort(new DOMException("HLS 请求超时", "TimeoutError")),
          requestTimeout
        );
        try {
          const credentials = omitCredentialsAfterFailure && attempt > 1 ? "omit" : "include";
          const response = await fetch(url, {
            credentials,
            signal: attemptController.signal
          });
          if (!response.ok) {
            const error = new Error(`HTTP ${response.status} ${response.statusText}`);
            error.httpStatus = response.status;
            throw error;
          }
          return responseType === "text" ? await response.text() : await response.arrayBuffer();
        } catch (error) {
          if (error.name === "AbortError" || (signal == null ? void 0 : signal.aborted)) {
            throw error;
          }
          lastError = error;
          if ([400, 401, 403, 404].includes(error.httpStatus) && attempt >= 3) {
            break;
          }
          if (attempt < maxAttempts) {
            const retryDelay = Math.min(1e3 * 2 ** Math.min(attempt - 1, 6), maxRetryDelay) + Math.floor(Math.random() * 1e3);
            onRetry == null ? void 0 : onRetry({ attempt, retryDelay, error });
            await waitWithAbort(retryDelay, signal);
          }
        } finally {
          clearTimeout(timeout);
          signal == null ? void 0 : signal.removeEventListener("abort", forwardAbort);
        }
      }
      throw new Error(`获取 HLS 资源失败：${url}
  ${(lastError == null ? void 0 : lastError.message) || lastError}`);
    }
    async function resolveHlsMediaPlaylist(playlistUrl, signal, depth = 0) {
      if (depth > 3) {
        throw new Error("HLS 播放列表嵌套过深");
      }
      const text = await fetchHlsResource(playlistUrl, signal, "text", {
        omitCredentialsAfterFailure: true
      });
      const lines = text.split(/\r?\n/).map((line) => line.trim()).filter(Boolean);
      const variants = [];
      for (let index = 0; index < lines.length; index += 1) {
        if (!lines[index].startsWith("#EXT-X-STREAM-INF:")) continue;
        const attributes = parseHlsAttributes(lines[index]);
        const variantPath = lines.slice(index + 1).find((line) => !line.startsWith("#"));
        if (variantPath) {
          variants.push({
            bandwidth: Number(attributes.BANDWIDTH || 0),
            url: new URL(variantPath, playlistUrl).href
          });
        }
      }
      if (variants.length > 0) {
        variants.sort((left, right) => right.bandwidth - left.bandwidth);
        return resolveHlsMediaPlaylist(variants[0].url, signal, depth + 1);
      }
      let mediaSequence = 0;
      let currentKey = null;
      let pendingDuration = 0;
      const segments = [];
      for (const line of lines) {
        if (line.startsWith("#EXT-X-MEDIA-SEQUENCE:")) {
          mediaSequence = Number.parseInt(line.split(":")[1], 10) || 0;
        } else if (line.startsWith("#EXT-X-KEY:")) {
          const attributes = parseHlsAttributes(line);
          if (attributes.METHOD === "NONE") {
            currentKey = null;
          } else if (attributes.METHOD === "AES-128" && attributes.URI) {
            currentKey = {
              method: attributes.METHOD,
              url: new URL(attributes.URI, playlistUrl).href,
              iv: attributes.IV ? parseHlsIv(attributes.IV) : null
            };
          } else {
            throw new Error(`不支持的 HLS 加密方式：${attributes.METHOD || "未知"}`);
          }
        } else if (line.startsWith("#EXTINF:")) {
          pendingDuration = Number.parseFloat(line.slice("#EXTINF:".length)) || 0;
        } else if (line.startsWith("#EXT-X-BYTERANGE:") || line.startsWith("#EXT-X-MAP:")) {
          throw new Error("暂不支持 Byte Range 或 fMP4 格式的 HLS 录播");
        } else if (!line.startsWith("#")) {
          segments.push({
            url: new URL(line, playlistUrl).href,
            sequence: mediaSequence + segments.length,
            duration: pendingDuration,
            key: currentKey ? { ...currentKey } : null
          });
          pendingDuration = 0;
        }
      }
      if (segments.length === 0) {
        throw new Error("HLS 播放列表中没有视频分片");
      }
      return { playlistUrl, segments };
    }
    function sanitizeFileName(fileName) {
      return fileName.replace(/[\\/:*?"<>|]/g, "_").replace(/\s+/g, " ").trim();
    }
    async function cleanStaleHlsFiles(root) {
      try {
        const staleBefore = Date.now() - 24 * 60 * 60 * 1e3;
        for await (const [name, handle] of root.entries()) {
          if (!name.startsWith(HLS_TEMP_FILE_PREFIX) || handle.kind !== "file") continue;
          const file = await handle.getFile();
          if (file.lastModified < staleBefore) {
            await root.removeEntry(name);
          }
        }
      } catch (error) {
        console.warn("[PKU Art] 清理 HLS 临时文件失败", error);
      }
    }
    async function createHlsOutput(fileName) {
      var _a, _b;
      if (window.top === window.self && typeof window.showSaveFilePicker === "function") {
        const fileHandle2 = await window.showSaveFilePicker({
          suggestedName: fileName,
          types: [
            {
              description: "MPEG-TS 视频",
              accept: { "video/mp2t": [".ts"] }
            }
          ]
        });
        const writable2 = await fileHandle2.createWritable();
        return {
          type: "file-picker",
          write: (chunk) => writable2.write(chunk),
          close: () => writable2.close(),
          abort: () => writable2.abort()
        };
      }
      if (!((_a = navigator.storage) == null ? void 0 : _a.getDirectory)) {
        throw new Error("当前浏览器不支持大文件流式写入，请使用最新版 Chrome/Edge/Safari");
      }
      const root = await navigator.storage.getDirectory();
      void cleanStaleHlsFiles(root);
      const tempName = `${HLS_TEMP_FILE_PREFIX}${Date.now()}-${((_b = crypto.randomUUID) == null ? void 0 : _b.call(crypto)) || Math.random()}.ts`;
      const fileHandle = await root.getFileHandle(tempName, { create: true });
      const writable = await fileHandle.createWritable();
      let isClosed = false;
      return {
        type: "browser-download",
        async write(chunk) {
          await writable.write(chunk);
        },
        async close() {
          await writable.close();
          isClosed = true;
          const file = await fileHandle.getFile();
          const objectUrl = URL.createObjectURL(file);
          const link = document.createElement("a");
          link.href = objectUrl;
          link.download = fileName;
          link.style.display = "none";
          document.body.appendChild(link);
          link.click();
          link.remove();
          setTimeout(async () => {
            URL.revokeObjectURL(objectUrl);
            try {
              await root.removeEntry(tempName);
            } catch (error) {
              console.warn("[PKU Art] 清理 HLS 临时文件失败", error);
            }
          }, 5 * 60 * 1e3);
        },
        async abort() {
          if (!isClosed) {
            await writable.abort().catch(() => {
            });
          }
          await root.removeEntry(tempName).catch(() => {
          });
        }
      };
    }
    async function downloadHlsVideo({ playlistUrl, fileName, signal, onProgress }) {
      const output = await createHlsOutput(fileName);
      let outputClosed = false;
      const requestController = new AbortController();
      const forwardAbort = () => requestController.abort(signal.reason);
      if (signal.aborted) {
        forwardAbort();
      } else {
        signal.addEventListener("abort", forwardAbort, { once: true });
      }
      const requestSignal = requestController.signal;
      try {
        onProgress({ stage: "正在读取视频信息…" });
        const { segments } = await resolveHlsMediaPlaylist(playlistUrl, requestSignal);
        const keyPromises = new Map();
        let downloadedBytes = 0;
        let completedSegments = 0;
        const startedAt = Date.now();
        const concurrency = 8;
        const prefetchWindow = concurrency * 3;
        const reportProgress = (stage, status = "active") => {
          const elapsedSeconds = Math.max((Date.now() - startedAt) / 1e3, 0.1);
          const speed = downloadedBytes / elapsedSeconds;
          const remainingSeconds = speed && completedSegments > 0 ? Math.round((segments.length - completedSegments) / completedSegments * elapsedSeconds) : null;
          onProgress({
            stage,
            completedSegments,
            totalSegments: segments.length,
            downloadedBytes,
            bytesPerSecond: speed,
            remainingSeconds,
            status
          });
        };
        const getCryptoKey = (keyUrl) => {
          if (!keyPromises.has(keyUrl)) {
            keyPromises.set(
              keyUrl,
              fetchHlsResource(keyUrl, requestSignal).then((rawKey) => {
                if (rawKey.byteLength !== 16) {
                  throw new Error(`HLS 密钥长度异常：${rawKey.byteLength} 字节`);
                }
                return crypto.subtle.importKey("raw", rawKey, { name: "AES-CBC" }, false, ["decrypt"]);
              })
            );
          }
          return keyPromises.get(keyUrl);
        };
        const downloadSegment = async (segment, index) => {
          const encrypted = await fetchHlsResource(segment.url, requestSignal, "arrayBuffer", {
            maxAttempts: Number.POSITIVE_INFINITY,
            omitCredentialsAfterFailure: true,
            requestTimeout: 3e4,
            onRetry({ attempt, retryDelay }) {
              reportProgress(
                `分片 ${index + 1} 响应较慢，${Math.ceil(retryDelay / 1e3)} 秒后切换节点（第 ${attempt} 次重试）…`,
                "warning"
              );
            }
          });
          if (!segment.key) {
            return encrypted;
          }
          const key = await getCryptoKey(segment.key.url);
          const iv = segment.key.iv || createHlsSequenceIv(segment.sequence);
          return crypto.subtle.decrypt({ name: "AES-CBC", iv }, key, encrypted);
        };
        const waitingTasks = [];
        let activeTasks = 0;
        const pumpTasks = () => {
          while (activeTasks < concurrency && waitingTasks.length > 0) {
            const task = waitingTasks.shift();
            activeTasks += 1;
            Promise.resolve().then(task.run).then(
              (chunk) => task.resolve({ chunk }),
              (error) => task.resolve({ error })
            ).finally(() => {
              activeTasks -= 1;
              pumpTasks();
            });
          }
        };
        const scheduleSegment = (segment, index) => new Promise((resolve) => {
          waitingTasks.push({ run: () => downloadSegment(segment, index), resolve });
          pumpTasks();
        });
        const segmentDownloads = new Array(segments.length);
        const initialWindowSize = Math.min(prefetchWindow, segments.length);
        for (let index = 0; index < initialWindowSize; index += 1) {
          segmentDownloads[index] = scheduleSegment(segments[index], index);
        }
        for (let index = 0; index < segments.length; index += 1) {
          if (signal.aborted) {
            throw new DOMException("下载已取消", "AbortError");
          }
          const result = await segmentDownloads[index];
          if (result.error) {
            throw result.error;
          }
          const { chunk } = result;
          const nextIndex = index + prefetchWindow;
          if (nextIndex < segments.length) {
            segmentDownloads[nextIndex] = scheduleSegment(segments[nextIndex], nextIndex);
          }
          segmentDownloads[index] = null;
          await output.write(chunk);
          downloadedBytes += chunk.byteLength;
          completedSegments += 1;
          reportProgress("正在下载视频分片…");
        }
        onProgress({ stage: "正在保存 TS 文件…" });
        await output.close();
        outputClosed = true;
        return { outputType: output.type, downloadedBytes, segmentCount: segments.length };
      } catch (error) {
        requestController.abort(error);
        if (!outputClosed) {
          await output.abort().catch(() => {
          });
        }
        throw error;
      } finally {
        signal.removeEventListener("abort", forwardAbort);
      }
    }
    async function initializeDirectDownload() {
      const url = window.location.href;
      if (!/^https:\/\/onlineroomse\.pku\.edu\.cn\/player\?course_id\S*$/.test(url)) return;
      console.log("[PKU Art] Injected directDownload() at " + ( new Date()).toLocaleString());
      const originalSend = XMLHttpRequest.prototype.send;
      let downloadUrl = "";
      let downloadJson = "";
      let courseName = "";
      let subTitle = "";
      let lecturerName = "";
      let fileName = "";
      let isHls = false;
      const RELOAD_ATTEMPTS_KEY = "PKU_ART_DIRECT_DOWNLOAD_RELOAD_ATTEMPTS";
      const MAX_RELOAD_ATTEMPTS = 3;
      const patchedSend = function() {
        try {
          this.addEventListener("load", function() {
            var _b, _c, _d;
            if ((this.responseURL || "").includes("get-sub-info-by-auth-data")) {
              try {
                downloadJson = typeof this.response === "string" ? JSON.parse(this.response) : this.response;
              } catch (error) {
                console.error("[PKU Art] 录播信息解析失败", error);
                return;
              }
              if (!((_c = (_b = downloadJson == null ? void 0 : downloadJson.list) == null ? void 0 : _b[0]) == null ? void 0 : _c.sub_content)) {
                console.warn("[PKU Art] 录播信息中缺少可下载资源", downloadJson);
                downloadJson = "";
                return;
              }
              try {
                sessionStorage.removeItem(RELOAD_ATTEMPTS_KEY);
              } catch (error) {
                console.warn("[PKU Art] 无法清除重载计数", error);
              }
              console.log("[PKU Art] XHR 响应结果：\n", downloadJson);
              courseName = downloadJson.list[0].title;
              subTitle = downloadJson.list[0].sub_title;
              lecturerName = downloadJson.list[0].lecturer_name;
              try {
                const filmContent = JSON.parse(downloadJson.list[0].sub_content);
                const playback = filmContent.save_playback;
                const contents = playback == null ? void 0 : playback.contents;
                const firstSource = Array.isArray(contents) ? ((_d = contents[0]) == null ? void 0 : _d.preview) || contents[0] : contents;
                downloadUrl = typeof firstSource === "string" ? firstSource : "";
                if (!downloadUrl) {
                  throw new Error("录播资源地址为空");
                }
                isHls = (playback == null ? void 0 : playback.is_m3u8) === "yes" || /\.m3u8(?:$|\?)/i.test(downloadUrl);
                fileName = sanitizeFileName(
                  `${courseName} - ${subTitle} - ${lecturerName}.${isHls ? "ts" : "mp4"}`
                );
                console.log("[PKU Art] 下载链接解析成功：\n", downloadUrl);
              } catch (error) {
                console.error("[PKU Art] 录播资源地址解析失败", error);
                downloadJson = "";
              }
            }
          });
        } catch (err) {
          console.warn("[PKU Art] XHR 监听挂载失败", err);
        }
        return originalSend.apply(this, arguments);
      };
      XMLHttpRequest.prototype.send = patchedSend;
      const INJECTION_OBSERVATION_MS = 3e3;
      const didCaptureDownloadInfo = await new Promise((resolve) => {
        const injectionStartTime = Date.now();
        const checkExist = setInterval(() => {
          const footer = document.querySelector(".course-info__wrap .course-info__footer");
          if (downloadJson && footer) {
            console.log("[PKU Art] 页面加载完成，下载链接解析成功\n", downloadJson);
            clearInterval(checkExist);
            resolve(true);
            return;
          }
          if (footer && !downloadJson && Date.now() - injectionStartTime >= INJECTION_OBSERVATION_MS) {
            clearInterval(checkExist);
            let shouldContinue = true;
            try {
              let currentAttempts = Number(sessionStorage.getItem(RELOAD_ATTEMPTS_KEY) || "0");
              if (Number.isNaN(currentAttempts) || currentAttempts < 0) {
                currentAttempts = 0;
              }
              if (currentAttempts >= MAX_RELOAD_ATTEMPTS) {
                console.warn(`[PKU Art] 已尝试强制重载 ${currentAttempts} 次，停止自动重载`);
              } else {
                sessionStorage.setItem(RELOAD_ATTEMPTS_KEY, String(currentAttempts + 1));
                console.warn("[PKU Art] 未能及时截获课程数据，即将刷新页面重试");
                shouldContinue = false;
                window.location.reload();
              }
            } catch (error) {
              console.warn("[PKU Art] 记录重载次数失败，尝试通过刷新页面恢复", error);
              shouldContinue = false;
              window.location.reload();
            }
            resolve(shouldContinue);
          }
        }, 500);
      });
      if (XMLHttpRequest.prototype.send === patchedSend) {
        XMLHttpRequest.prototype.send = originalSend;
      }
      if (!didCaptureDownloadInfo || !downloadJson) {
        return;
      }
      const downloadAreaFooter = document.querySelector(".course-info__wrap .course-info__footer");
      if (!downloadAreaFooter) {
        console.warn("[PKU Art] 未找到 course-info__footer，无法注入下载功能");
        return;
      }
      const replayTitle = document.querySelector(".course-info__wrap .course-info__header > span");
      if (replayTitle) {
        replayTitle.innerText = `${courseName} - ${subTitle} - ${lecturerName}`;
      }
      while (downloadAreaFooter.firstChild) {
        downloadAreaFooter.removeChild(downloadAreaFooter.firstChild);
      }
      const createFooterButton = (id, label, icon) => {
        const button = document.createElement("button");
        button.id = id;
        button.type = "button";
        button.className = "PKU-Art";
        button.innerHTML = `<span class="PKU-Art">${icon}</span><span class="PKU-Art">${label}</span>`;
        return button;
      };
      const downloadButton = createFooterButton("injectDownloadButton", "下载视频", downloadIcon);
      const copyDownloadUrlButton = isHls ? null : createFooterButton("injectCopyDownloadUrlButton", "复制链接地址", linkIcon);
      let downloadSwitchArea = null;
      let switchInput = null;
      if (isHls) {
        downloadAreaFooter.classList.add("hls-download");
      } else {
        downloadSwitchArea = document.createElement("div");
        downloadSwitchArea.id = "injectDownloadSwitchArea";
        downloadSwitchArea.className = "PKU-Art";
        downloadSwitchArea.innerHTML = `
  <input type="checkbox" id="injectDownloadSwitch" class="PKU-Art" checked>
  <label for="injectDownloadSwitch"></label>
  <span id="injectDownloadSwitchDesc" class="PKU-Art">自动重命名</span>
  `;
        downloadSwitchArea.addEventListener("click", (event) => {
          const isCheckboxOrLabel = event.target.id === "injectDownloadSwitch" || event.target.htmlFor === "injectDownloadSwitch";
          if (!isCheckboxOrLabel) {
            switchInput.checked = !switchInput.checked;
          }
        });
        switchInput = downloadSwitchArea.querySelector("#injectDownloadSwitch");
      }
      downloadAreaFooter.appendChild(downloadButton);
      if (copyDownloadUrlButton) {
        downloadAreaFooter.appendChild(copyDownloadUrlButton);
      }
      if (downloadSwitchArea) {
        downloadAreaFooter.appendChild(downloadSwitchArea);
      }
      const isSafari = navigator.userAgent.includes("Safari") && !navigator.userAgent.includes("Chrome");
      const renameSupported = isHls || typeof _GM_download === "function";
      if (!renameSupported) {
        downloadSwitchArea.remove();
        downloadAreaFooter.classList.add("rename-unsupported");
        const renameUnsupportedTip = document.createElement("div");
        renameUnsupportedTip.id = "injectDownloadRenameUnsupported";
        renameUnsupportedTip.className = "PKU-Art";
        const warningIcon = isSafari ? '<span class="PKU-Art i-warning"></span>' : "";
        const tipText = isSafari ? "Safari + UserScripts 不支持重命名文件" : "当前环境不支持自动重命名文件";
        renameUnsupportedTip.innerHTML = `${warningIcon}<span class="PKU-Art">${tipText}</span>`;
        downloadAreaFooter.appendChild(renameUnsupportedTip);
      }
      const copySupported = typeof _GM_setClipboard === "function" || navigator.clipboard && navigator.clipboard.writeText;
      if (copyDownloadUrlButton && !copySupported) {
        copyDownloadUrlButton.disabled = true;
        copyDownloadUrlButton.querySelector("span:last-child").textContent = "复制链接不可用";
      }
      let currentDownload = null;
      let isDownloading = false;
      const escapeHtml = (value) => String(value).replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;").replaceAll('"', "&quot;").replaceAll("'", "&#039;");
      const formatRemainingTime = (seconds) => {
        if (!Number.isFinite(seconds)) return "";
        if (seconds < 60) return `预计还需 ${Math.max(1, seconds)} 秒`;
        if (seconds < 3600) return `预计还需 ${Math.floor(seconds / 60)} 分 ${seconds % 60} 秒`;
        const hours = Math.floor(seconds / 3600);
        const minutes = Math.floor(seconds % 3600 / 60);
        return `预计还需 ${hours} 小时${minutes ? ` ${minutes} 分` : ""}`;
      };
      const getDownloadInfoMarkup = (renameEnabled) => {
        const fileLabel = renameEnabled ? "文件" : "建议文件名";
        const sourceLabel = isHls ? "HLS 源地址" : "文件源地址";
        let safeDownloadHref = "#";
        try {
          const parsedDownload = new URL(downloadUrl, window.location.href);
          if (parsedDownload.protocol === "http:" || parsedDownload.protocol === "https:") {
            safeDownloadHref = downloadUrl;
          }
        } catch (_err) {}
        return `
  <div class="PKU-Art inject-download-info">
      <div class="PKU-Art inject-download-info-row">
          <span class="PKU-Art inject-download-info-label">${fileLabel}</span>
          <span class="PKU-Art inject-download-file-name" title="${escapeHtml(fileName)}">${escapeHtml(fileName)}</span>
      </div>
      <div class="PKU-Art inject-download-info-row">
          <span class="PKU-Art inject-download-info-label">来源</span>
          <a class="PKU-Art" target="_blank" rel="noopener noreferrer" href="${escapeHtml(safeDownloadHref)}">${sourceLabel}</a>
      </div>
  </div>`;
      };
      const renderDownloadStatus = ({
        title,
        detail = "",
        state = "active",
        progress = null,
        renameEnabled = true
      }) => {
        const downloadTip = document.getElementById("injectDownloadTip");
        const downloadTipText = document.getElementById("injectDownloadTipText");
        if (!downloadTip || !downloadTipText) return;
        downloadTip.dataset.state = state;
        const progressMarkup = progress ? `
  <div class="PKU-Art inject-download-progress" role="progressbar" aria-label="下载进度" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${progress.percent.toFixed(2)}">
      <span class="PKU-Art" style="width: ${Math.min(100, Math.max(0, progress.percent))}%"></span>
  </div>
  <div class="PKU-Art inject-download-metrics">${progress.items.filter(Boolean).map((item) => `<span class="PKU-Art">${escapeHtml(item)}</span>`).join("")}</div>` : "";
        const noticeMarkup = isHls ? '<div class="PKU-Art inject-download-notice">自 2026 年 09 月开始，教学网对视频进行了加密，下载速度和稳定性可能有所下降，且只能下载 .ts 格式（需要使用 IINA 或 VLC 等播放器播放）。</div>' : "";
        downloadTipText.innerHTML = `
  <div class="PKU-Art inject-download-status-title">${escapeHtml(title)}</div>
  ${detail ? `<div class="PKU-Art inject-download-status-detail">${escapeHtml(detail)}</div>` : ""}
  ${progressMarkup}
  ${getDownloadInfoMarkup(renameEnabled)}
  ${noticeMarkup}`;
      };
      const formatDownloadError = (error) => {
        const message = String((error == null ? void 0 : error.message) || error || "未知错误");
        return message.replace(/^获取 HLS 资源失败：[^\n]+\n?/, "获取视频资源失败：");
      };
      const shouldUseManagedDownload = () => isHls || Boolean(renameSupported && (switchInput == null ? void 0 : switchInput.checked));
      const startDownload = async (renameEnabled) => {
        const cancelBtn = document.getElementById("injectCancelDownload");
        const restartBtn = document.getElementById("injectRestartDownload");
        if (!renameEnabled) {
          window.open(downloadUrl, "_blank");
          renderDownloadStatus({
            title: "已在新窗口打开源文件",
            detail: "浏览器将接管后续下载。",
            state: "success",
            renameEnabled
          });
          cancelBtn.disabled = true;
          restartBtn.disabled = false;
          isDownloading = false;
          return;
        }
        isDownloading = true;
        cancelBtn.disabled = false;
        restartBtn.disabled = true;
        renderDownloadStatus({
          title: "正在准备下载…",
          detail: isHls ? "将保存为 TS 文件；下载过程中请保持本页面打开。" : "下载过程中请保持本页面打开。",
          renameEnabled
        });
        if (isHls) {
          const abortController = new AbortController();
          currentDownload = { abort: () => abortController.abort() };
          window.addEventListener(
            "beforeunload",
            () => {
              if (currentDownload) {
                currentDownload.abort();
              }
            },
            { once: true }
          );
          try {
            const result = await downloadHlsVideo({
              playlistUrl: downloadUrl,
              fileName,
              signal: abortController.signal,
              onProgress(progress) {
                if (!progress.totalSegments) {
                  renderDownloadStatus({
                    title: progress.stage,
                    detail: "将保存为 TS 文件；下载过程中请保持本页面打开。",
                    state: progress.status || "active",
                    renameEnabled
                  });
                  return;
                }
                const percent = progress.completedSegments / progress.totalSegments * 100;
                const downloadedMiB = (progress.downloadedBytes / 1024 / 1024).toFixed(1);
                const speedMiB = (progress.bytesPerSecond / 1024 / 1024).toFixed(1);
                renderDownloadStatus({
                  title: progress.stage,
                  detail: "下载过程中请保持本页面打开。网络波动时会自动切换节点重试。",
                  state: progress.status || "active",
                  progress: {
                    percent,
                    items: [
                      `${percent.toFixed(1)}%`,
                      `${progress.completedSegments}/${progress.totalSegments} 个分片`,
                      `已写入 ${downloadedMiB} MiB`,
                      progress.bytesPerSecond > 0 ? `${speedMiB} MiB/s` : "正在计算速度",
                      formatRemainingTime(progress.remainingSeconds)
                    ]
                  },
                  renameEnabled
                });
              }
            });
            renderDownloadStatus({
              title: result.outputType === "browser-download" ? "视频处理完成" : "下载完成",
              detail: result.outputType === "browser-download" ? "浏览器正在保存 TS 文件，请留意下载列表。" : "TS 文件已保存到所选位置。",
              state: "success",
              renameEnabled
            });
          } catch (error) {
            if (error.name === "AbortError") {
              renderDownloadStatus({
                title: "下载已取消",
                detail: "本次下载产生的临时文件已清理。",
                state: "neutral",
                renameEnabled
              });
            } else {
              console.error("[PKU Art] HLS 下载失败", error);
              renderDownloadStatus({
                title: "下载失败",
                detail: formatDownloadError(error),
                state: "error",
                renameEnabled
              });
            }
          } finally {
            currentDownload = null;
            isDownloading = false;
            cancelBtn.disabled = true;
            restartBtn.disabled = false;
          }
          return;
        }
        try {
          let lastPrintTime = 0;
          let lastBytesLoaded = 0;
          let averageSpeed = 0;
          const SMOOTHING_FACTOR = 0.02;
          currentDownload = _GM_download({
            url: downloadUrl,
            name: fileName,
            saveAs: true,
            onerror(event) {
              console.error("[PKU Art] 下载失败：", event);
              isDownloading = false;
              currentDownload = null;
              cancelBtn.disabled = true;
              restartBtn.disabled = false;
              renderDownloadStatus({
                title: "下载失败",
                detail: event.error || "浏览器未能完成下载。",
                state: "error",
                renameEnabled
              });
            },
            onprogress(event) {
              const currentTime = Date.now();
              if (event.total && currentTime - lastPrintTime >= 100) {
                const percentComplete = event.loaded / event.total * 100;
                const currentProgress = percentComplete.toFixed(2);
                const bytesDownloadedInLast100ms = event.loaded - lastBytesLoaded;
                const lastSpeed = bytesDownloadedInLast100ms / (currentTime - lastPrintTime);
                averageSpeed = SMOOTHING_FACTOR * lastSpeed + (1 - SMOOTHING_FACTOR) * averageSpeed;
                const bytesRemaining = event.total - event.loaded;
                const estimatedTimeRemaining = bytesRemaining / averageSpeed;
                let estimatedTimeRemainingSeconds = Math.round(estimatedTimeRemaining / 1e3);
                if (Number.isNaN(estimatedTimeRemainingSeconds) || estimatedTimeRemainingSeconds > 9999) {
                  estimatedTimeRemainingSeconds = "inf";
                }
                renderDownloadStatus({
                  title: "正在下载视频…",
                  detail: "下载过程中请保持本页面打开。",
                  progress: {
                    percent: percentComplete,
                    items: [
                      `${currentProgress}%`,
                      estimatedTimeRemainingSeconds === "inf" ? "正在估算剩余时间" : formatRemainingTime(estimatedTimeRemainingSeconds)
                    ]
                  },
                  renameEnabled
                });
                lastPrintTime = currentTime;
                lastBytesLoaded = event.loaded;
              }
            },
            onload() {
              isDownloading = false;
              currentDownload = null;
              cancelBtn.disabled = true;
              restartBtn.disabled = false;
              renderDownloadStatus({ title: "下载完成", state: "success", renameEnabled });
            }
          });
          window.addEventListener(
            "beforeunload",
            () => {
              if (currentDownload) {
                currentDownload.abort();
              }
            },
            { once: true }
          );
        } catch (error) {
          console.warn("[PKU Art] GM_download 调用失败，回退到新窗口下载", error);
          window.open(downloadUrl, "_blank");
          isDownloading = false;
          currentDownload = null;
          cancelBtn.disabled = true;
          restartBtn.disabled = false;
          renderDownloadStatus({
            title: "已在新窗口打开源文件",
            detail: "当前环境不支持自动重命名，浏览器将接管后续下载。",
            state: "neutral",
            renameEnabled: false
          });
          alert("看上去当前环境不支持自动重命名功能，已尝试使用新标签页下载");
        }
      };
      downloadButton.addEventListener("click", async () => {
        console.log(`[PKU Art] 已启动下载：
  文件名：${fileName}
  源地址：${downloadUrl}`);
        const renameEnabled = shouldUseManagedDownload();
        const existingTip = document.getElementById("injectDownloadTip");
        if (existingTip) {
          if (isDownloading) {
            alert("正在下载中，请先取消当前下载");
            return;
          }
          startDownload(renameEnabled);
          return;
        }
        const downloadTip = document.createElement("div");
        downloadTip.id = "injectDownloadTip";
        downloadTip.className = "PKU-Art";
        const downloadTipText = document.createElement("div");
        downloadTipText.id = "injectDownloadTipText";
        downloadTipText.className = "PKU-Art";
        const downloadTipActions = document.createElement("div");
        downloadTipActions.id = "injectDownloadTipActions";
        downloadTipActions.className = "PKU-Art";
        const cancelBtn = document.createElement("button");
        cancelBtn.id = "injectCancelDownload";
        cancelBtn.className = "PKU-Art";
        cancelBtn.innerHTML = `${closeIcon}<span>取消下载</span>`;
        cancelBtn.disabled = true;
        const restartBtn = document.createElement("button");
        restartBtn.id = "injectRestartDownload";
        restartBtn.className = "PKU-Art";
        restartBtn.innerHTML = `${refreshIcon}<span>重新下载</span>`;
        restartBtn.disabled = true;
        cancelBtn.addEventListener("click", () => {
          if (currentDownload && isDownloading) {
            currentDownload.abort();
            if (isHls) {
              cancelBtn.disabled = true;
              renderDownloadStatus({
                title: "正在取消下载…",
                detail: "正在停止网络请求并清理临时文件。",
                state: "neutral"
              });
              return;
            }
            currentDownload = null;
            isDownloading = false;
            cancelBtn.disabled = true;
            restartBtn.disabled = false;
            renderDownloadStatus({ title: "下载已取消", state: "neutral", renameEnabled });
          }
        });
        restartBtn.addEventListener("click", () => {
          const renameEnabled2 = shouldUseManagedDownload();
          startDownload(renameEnabled2);
        });
        downloadTipActions.appendChild(cancelBtn);
        downloadTipActions.appendChild(restartBtn);
        downloadTip.appendChild(downloadTipText);
        downloadTip.appendChild(downloadTipActions);
        downloadAreaFooter.insertBefore(downloadTip, downloadAreaFooter.firstElementChild);
        startDownload(renameEnabled);
      });
      copyDownloadUrlButton == null ? void 0 : copyDownloadUrlButton.addEventListener("click", async () => {
        if (copyDownloadUrlButton.disabled) {
          return;
        }
        console.log(`[PKU Art] 已复制下载链接：
  ${downloadUrl}`);
        try {
          if (typeof _GM_setClipboard === "function") {
            _GM_setClipboard(downloadUrl);
          } else if (navigator.clipboard && navigator.clipboard.writeText) {
            await navigator.clipboard.writeText(downloadUrl);
          } else {
            throw new Error("clipboard unsupported");
          }
          alert("下载链接已复制到剪贴板，但是因为存在鉴权，仍可能无法直接使用外部工具下载");
        } catch (error) {
          console.warn("[PKU Art] 复制下载链接失败，将提供备用方案", error);
          const manualCopy = prompt("复制下载链接失败，请手动复制下面的链接", downloadUrl);
          if (manualCopy === null) {
            alert("未能复制下载链接，请尝试手动选中复制");
          }
        }
      });
    }
    function fixVideoPlayLayout() {
      if (!/^https:\/\/course\.pku\.edu\.cn\/webapps\/\S*playVideo\S*$/i.test(window.location.href)) {
        return;
      }
      const apply = () => {
        const frames = document.querySelectorAll("iframe");
        frames.forEach((frame) => {
          const src = (frame.getAttribute("src") || "").trim().toLowerCase();
          const idName = `${frame.id || ""} ${frame.name || ""}`;
          const isVideoSrc = /onlineroomse|player|livingroom|video/.test(src);
          const isHiddenOrBlank = !src || src === "about:blank"
            || frame.getAttribute("width") === "0" || frame.getAttribute("height") === "0"
            || /session|hidden|blank/i.test(idName);
          if (isHiddenOrBlank && !isVideoSrc) {
            frame.style.setProperty("display", "none", "important");
            frame.style.setProperty("height", "0", "important");
            frame.style.setProperty("min-height", "0", "important");
            return;
          }
          if (isVideoSrc || frame.closest("#containerdiv")) {
            frame.style.setProperty("display", "block", "important");
            frame.style.setProperty("width", "100%", "important");
            frame.style.setProperty("max-width", "100%", "important");
            frame.style.setProperty("height", "calc(100vh - 68px)", "important");
            frame.style.setProperty("min-height", "480px", "important");
          }
        });
        const playerFrame = document.querySelector(
          "iframe[src*='onlineroomse' i], iframe[src*='player' i], iframe[src*='livingroom' i], #containerdiv iframe, #content iframe"
        );
        if (playerFrame) {
          const rect = playerFrame.getBoundingClientRect();
          if (rect.top > 180) {
            window.scrollTo({ top: Math.max(0, window.scrollY + rect.top - 64), behavior: "instant" });
          }
        }
      };
      apply();
      window.addEventListener("load", apply, { once: true });
      setTimeout(apply, 150);
      setTimeout(apply, 600);
    }
    function redirectGlobalMoreLink() {
      if (!/^https:\/\/course\.pku\.edu\.cn\//.test(window.location.href)) {
        return;
      }
      let intervalId;
      const updateMoreLink = () => {
        const moreLink = document.querySelector("#global-more-link > a");
        if (moreLink) {
          console.log("[PKU Art] replaceMore() has been used at " + ( new Date()).toLocaleString());
          moreLink.href = "/webapps/bb-social-learning-BBLEARN/execute/mybb?cmd=display&toolId=MyGradesOnMyBb_____MyGradesTool";
          if (intervalId) {
            clearInterval(intervalId);
          }
        }
      };
      intervalId = setInterval(updateMoreLink, 50);
      document.addEventListener("DOMContentLoaded", updateMoreLink);
    }
    function enableDirectOpenLinks() {
      if (!/^https:\/\/course\.pku\.edu\.cn\//.test(window.location.href)) {
        return;
      }
      const stripOnclickHandlers = () => {
        const links = document.querySelectorAll("a[onclick][href]");
        links.forEach((link) => {
          if (link.dataset.pkuArtProcessed) return;
          const href = link.getAttribute("href");
          if (href && !href.startsWith("/") && !href.startsWith("#")) {
            link.removeAttribute("onclick");
            console.log("[PKU Art] 直接打开链接:", href);
          }
          link.dataset.pkuArtProcessed = "true";
        });
      };
      stripOnclickHandlers();
      const observer = new MutationObserver((mutations) => {
        mutations.forEach((mutation) => {
          if (mutation.type === "childList") {
            stripOnclickHandlers();
          }
        });
      });
      const observeBody = () => {
        if (document.body) {
          observer.observe(document.body, {
            childList: true,
            subtree: true
          });
        }
      };
      observeBody();
      if (!document.body) {
        document.addEventListener("DOMContentLoaded", observeBody);
      }
      document.addEventListener("DOMContentLoaded", stripOnclickHandlers);
    }
    function manageElectiveCourseQueryForm() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/courseQuery\/\S*$/.test(
        window.location.href
      )) {
        return;
      }
      console.log("[PKU Art] manageElectiveCourseQueryForm() has been used at " + ( new Date()).toLocaleString());
      const STORAGE_KEY = "pku_elective_form_values";
      const form = document.getElementById("qyForm");
      function getTargetInputs() {
        if (!form) return [];
        const allInputs = form.querySelectorAll("input");
        return Array.from(allInputs).filter((input) => input.id !== "b_cancel" && input.id !== "b_query");
      }
      function saveFormValues() {
        const inputs = getTargetInputs();
        const formData = {};
        inputs.forEach((input) => {
          const key = input.id || input.name || input.getAttribute("data-key");
          if (key) {
            if (input.type === "checkbox" || input.type === "radio") {
              formData[key] = input.checked;
            } else {
              formData[key] = input.value;
            }
          }
        });
        localStorage.setItem(STORAGE_KEY, JSON.stringify(formData));
      }
      function restoreFormValues() {
        const savedData = localStorage.getItem(STORAGE_KEY);
        if (!savedData) {
          return;
        }
        try {
          const formData = JSON.parse(savedData);
          const inputs = getTargetInputs();
          inputs.forEach((input) => {
            const key = input.id || input.name || input.getAttribute("data-key");
            if (key && formData.hasOwnProperty(key)) {
              if (input.type === "checkbox" || input.type === "radio") {
                input.checked = formData[key];
              } else {
                input.value = formData[key];
              }
            }
          });
        } catch (e) {
          console.error("还原表单值失败:", e);
        }
      }
      function clearFormValues() {
        localStorage.removeItem(STORAGE_KEY);
      }
      function setupRadioSwitchPreservation() {
        var _a;
        const courseID = document.querySelector("#courseID");
        const courseName = document.querySelector("#courseName");
        if (!courseID || !courseName) return;
        let savedID = courseID.value;
        let savedName = courseName.value;
        (_a = document.querySelector("#kcfl")) == null ? void 0 : _a.addEventListener(
          "click",
          function(e) {
            if (e.target.matches("input[type=radio]")) {
              savedID = courseID.value;
              savedName = courseName.value;
              requestAnimationFrame(() => {
                if (courseID.value === "") courseID.value = savedID;
                if (courseName.value === "") courseName.value = savedName;
              });
            }
          },
          true
        );
        const observer = new MutationObserver(() => {
          if (courseID.value === "" && savedID) courseID.value = savedID;
          if (courseName.value === "" && savedName) courseName.value = savedName;
        });
        observer.observe(courseID, { attributes: true, attributeFilter: ["value"] });
        observer.observe(courseName, { attributes: true, attributeFilter: ["value"] });
      }
      function setupLocalStoragePersistence() {
        if (!form) {
          console.warn('未找到 id="qyForm" 的表单，localStorage 存储功能不可用');
          return;
        }
        restoreFormValues();
        const inputs = getTargetInputs();
        inputs.forEach((input) => {
          input.addEventListener("input", saveFormValues);
          input.addEventListener("change", saveFormValues);
        });
        const cancelBtn = document.getElementById("b_cancel");
        if (cancelBtn) {
          cancelBtn.addEventListener("click", function() {
            clearFormValues();
            const inputs2 = getTargetInputs();
            inputs2.forEach((input) => {
              if (input.type === "checkbox" || input.type === "radio") {
                input.checked = false;
              } else {
                input.value = "";
              }
            });
          });
        }
      }
      setupRadioSwitchPreservation();
      setupLocalStoragePersistence();
    }
    function refactorElectiveDatagrid() {
      const refactorPagination = () => {
        const tables = document.querySelectorAll("table.datagrid");
        tables.forEach((table) => {
          if (table.dataset.pkuArtPaginationRefactored) {
            return;
          }
          let paginationRow = table.querySelector('tr:has(> td > form[name="pageForm"])');
          if (!paginationRow) {
            const lastRow = table.querySelector("tbody > tr:last-child, tr:last-child");
            if (lastRow) {
              const hasPagination = [...lastRow.querySelectorAll("td")].some(
                (td) => /Page\s+\d+\s+of\s+\d+/.test(td.textContent)
              );
              if (hasPagination) {
                paginationRow = lastRow;
              }
            }
          }
          if (!paginationRow) {
            return;
          }
          const paginationTds = [...paginationRow.querySelectorAll('td:not([align="left"])')];
          if (paginationTds.length === 0) {
            return;
          }
          const isSinglePage = paginationTds.some((td) => td.textContent.trim().startsWith("Page 1 of 1"));
          if (isSinglePage) {
            console.log(
              "[PKU Art] refactorPagination() removing single page navigation at " + ( new Date()).toLocaleString()
            );
            paginationTds.forEach((td) => td.remove());
            table.dataset.pkuArtPaginationRefactored = "true";
            return;
          }
          console.log("[PKU Art] refactorPagination() has been used at " + ( new Date()).toLocaleString());
          const navDiv = document.createElement("div");
          navDiv.classList.add("PKU-Art", "pku-art-navigation-area");
          paginationTds.forEach((td) => {
            navDiv.innerHTML += td.innerHTML;
            td.remove();
          });
          table.insertAdjacentElement("afterend", navDiv);
          table.dataset.pkuArtPaginationRefactored = "true";
        });
      };
      const refactorTableColumns = () => {
        const headerRow = document.querySelector("tr.datagrid-header");
        if (!headerRow) {
          return;
        }
        const headers = headerRow.querySelectorAll("th.datagrid");
        let pnpColumnIndex = -1;
        let limitColumnIndex = -1;
        headers.forEach((th, index) => {
          const text = th.textContent.trim();
          if (text === "自选P/NP") {
            pnpColumnIndex = index;
          } else if (text === "限数/已选") {
            limitColumnIndex = index;
          }
        });
        if (pnpColumnIndex === -1 && limitColumnIndex === -1) {
          return;
        }
        console.log(
          "[PKU Art] refactorTableColumns() found columns: P/NP=" + pnpColumnIndex + ", limit=" + limitColumnIndex
        );
        const dataRows = document.querySelectorAll("table.datagrid tr:not(.datagrid-header):not(.datagrid-footer)");
        dataRows.forEach((row) => {
          if (row.dataset.pkuArtTableRefactored) {
            return;
          }
          const cells = row.querySelectorAll("td.datagrid");
          if (pnpColumnIndex !== -1 && cells[pnpColumnIndex]) {
            const cell = cells[pnpColumnIndex];
            const text = cell.textContent.trim();
            if (text === "可申请") {
              cell.innerHTML = validIcon;
              cell.classList.add("PKU-Art", "pku-art-pnp-valid");
            } else if (text === "不可申请") {
              cell.innerHTML = invalidIcon;
              cell.classList.add("PKU-Art", "pku-art-pnp-invalid");
            }
          }
          if (limitColumnIndex !== -1 && cells[limitColumnIndex]) {
            const cell = cells[limitColumnIndex];
            const text = cell.textContent.trim();
            const match = text.match(/(\d+)\s*\/\s*(\d+)/);
            if (match) {
              const limit = parseInt(match[1], 10);
              const selected = parseInt(match[2], 10);
              if (selected >= limit) {
                cell.style.color = "var(--red-6)";
              } else {
                cell.style.color = "var(--blue-6)";
              }
              cell.classList.add("PKU-Art", "pku-art-limit-cell");
            }
          }
          row.dataset.pkuArtTableRefactored = "true";
        });
      };
      refactorPagination();
      refactorTableColumns();
    }
    function refactorElectiveCourseQueryPage() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/courseQuery\/(getCurriculmByForm\.do|queryCurriculum\.jsp)/.test(
        window.location.href
      )) {
        return;
      }
      refactorElectiveDatagrid();
      document.addEventListener("DOMContentLoaded", refactorElectiveDatagrid);
    }
    function refactorElectivePlanPage() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/electivePlan\/ElectivePlanController\.jpf/.test(
        window.location.href
      )) {
        return;
      }
      refactorElectiveDatagrid();
      document.addEventListener("DOMContentLoaded", refactorElectiveDatagrid);
    }
    function refactorElectiveFaqPage() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/help\/faqForUnderGrad\.jsp\S*$/.test(
        window.location.href
      )) {
        return;
      }
      const removeFunc = () => {
        const rows = document.querySelectorAll("table.datagrid tr");
        rows.forEach(function(tr) {
          if (tr.children.length === 1 && tr.firstElementChild.tagName === "TD") {
            const text = tr.firstElementChild.textContent.replace(/\u00A0/g, "").trim();
            if (text === "") {
              tr.remove();
            }
          }
        });
      };
      removeFunc();
      document.addEventListener("DOMContentLoaded", removeFunc);
    }
    function refactorElectiveSupplementPage() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/supplement\/\S*$/.test(
        window.location.href
      )) {
        return;
      }
      refactorElectiveDatagrid();
      document.addEventListener("DOMContentLoaded", refactorElectiveDatagrid);
    }
    function refactorIaaaPage() {
      if (!/^https:\/\/iaaa\.pku\.edu\.cn\/iaaa\/oauth\.jsp/.test(window.location.href)) {
        return;
      }
      const checkboxSelectors = [
        "#remember",
        "#remember_checkbox",
        "#rememberMe",
        'input[type="checkbox"][name="remember"]',
        'input[type="checkbox"][name="rememberMe"]'
      ];
      const findCheckbox = () => checkboxSelectors.map((selector) => document.querySelector(selector)).find(Boolean);
      const setupRememberToggle = () => {
        const rememberText = document.getElementById("remember_text");
        if (!rememberText) {
          return false;
        }
        const getNativeIcon = () => rememberText.querySelector("i");
        const ensureCustomIcon = () => {
          if (!rememberText.querySelector(".pku-art-remember-icon")) {
            const customIcon = document.createElement("span");
            customIcon.className = "PKU-Art pku-art-remember-icon";
            customIcon.setAttribute("aria-hidden", "true");
            rememberText.insertBefore(customIcon, rememberText.firstChild);
          }
        };
        const getCheckedState = () => {
          const checkbox = findCheckbox();
          if (checkbox) {
            return !!checkbox.checked;
          }
          const nativeIcon = getNativeIcon();
          if (nativeIcon) {
            return nativeIcon.classList.contains("fa-check-square-o");
          }
          return rememberText.classList.contains("is-checked");
        };
        const updateAppearance = () => {
          const checked = getCheckedState();
          rememberText.classList.toggle("is-checked", checked);
          rememberText.setAttribute("aria-checked", checked ? "true" : "false");
        };
        if (rememberText.dataset.pkuArtRememberBound !== "true") {
          rememberText.dataset.pkuArtRememberBound = "true";
          rememberText.classList.add("PKU-Art", "pku-art-remember-toggle");
          rememberText.setAttribute("role", "checkbox");
          rememberText.setAttribute("tabindex", "0");
          ensureCustomIcon();
          rememberText.addEventListener("click", () => {
            requestAnimationFrame(updateAppearance);
          });
          rememberText.addEventListener("keydown", (event) => {
            const isActivateKey = event.key === " " || event.key === "Spacebar" || event.key === "Enter";
            if (!isActivateKey) return;
            event.preventDefault();
            const checkbox = findCheckbox();
            if (checkbox) {
              checkbox.click();
            } else {
              rememberText.click();
            }
          });
        } else {
          ensureCustomIcon();
        }
        const rememberCheckbox = findCheckbox();
        if (rememberCheckbox) {
          rememberCheckbox.classList.add("PKU-Art", "pku-art-remember-checkbox");
          if (rememberCheckbox.dataset.pkuArtRememberChangeBound !== "true") {
            rememberCheckbox.addEventListener("change", updateAppearance);
            rememberCheckbox.dataset.pkuArtRememberChangeBound = "true";
          }
          if (!rememberCheckbox._pkuArtRememberObserver) {
            const attributeObserver = new MutationObserver(updateAppearance);
            attributeObserver.observe(rememberCheckbox, {
              attributes: true,
              attributeFilter: ["checked"]
            });
            rememberCheckbox._pkuArtRememberObserver = attributeObserver;
          }
        } else {
          const nativeIcon = getNativeIcon();
          if (nativeIcon && !nativeIcon._pkuArtRememberObserver) {
            const iconObserver = new MutationObserver(updateAppearance);
            iconObserver.observe(nativeIcon, {
              attributes: true,
              attributeFilter: ["class"]
            });
            nativeIcon._pkuArtRememberObserver = iconObserver;
          }
        }
        updateAppearance();
        return true;
      };
      const ensureToggle = () => setupRememberToggle();
      if (!ensureToggle()) {
        const observer = new MutationObserver(() => {
          if (ensureToggle()) {
            observer.disconnect();
          }
        });
        const startObserver = () => {
          if (document.body) {
            observer.observe(document.body, { childList: true, subtree: true });
          }
        };
        if (document.readyState === "loading") {
          document.addEventListener("DOMContentLoaded", () => {
            if (!ensureToggle()) {
              startObserver();
            } else {
              observer.disconnect();
            }
          });
        } else {
          startObserver();
        }
      }
    }
    function refactorElectiveWorkPage() {
      if (!/^https:\/\/elective\.pku\.edu\.cn\/elective2008\/edu\/pku\/stu\/elective\/controller\/electiveWork\/(ElectiveWorkController\.jpf|election\.jsp|electCourse\.do|cancelCourse\.do)\S*$/.test(
        window.location.href
      )) {
        return;
      }
      const refactorNotice = () => {
        const allTargetTds = document.querySelectorAll("td:has(> span.errmsg)");
        allTargetTds.forEach((targetTd) => {
          if (targetTd.dataset.pkuArtRefactored) {
            return;
          }
          const hasDirectTextNode = Array.from(targetTd.childNodes).some(
            (node) => node.nodeType === Node.TEXT_NODE && node.textContent.trim().length > 0
          );
          if (!hasDirectTextNode) {
            return;
          }
          const errmsgSpan = targetTd.querySelector(":scope > span.errmsg");
          if (!errmsgSpan) {
            return;
          }
          console.log("[PKU Art] refactorNotice() processing td at " + ( new Date()).toLocaleString());
          const errmsgText = errmsgSpan.textContent.trim();
          errmsgSpan.remove();
          const rawText = targetTd.textContent.trim();
          const parts = rawText.split(/(?=（\d+）)/).map((p) => p.trim()).filter(Boolean);
          targetTd.innerHTML = "";
          parts.forEach((part) => {
            const trimmedPart = part.trim();
            if (!trimmedPart) {
              return;
            }
            const span = document.createElement("span");
            span.className = "PKU-Art pku-art-elective-notice-item";
            span.textContent = trimmedPart.replace(/[，。]+$/, "");
            targetTd.appendChild(span);
          });
          errmsgSpan.textContent = errmsgText.replace(/[，。]+$/, "");
          targetTd.appendChild(errmsgSpan);
          targetTd.dataset.pkuArtRefactored = "true";
          targetTd.classList.add("PKU-Art", "pku-art-elective-notice");
        });
      };
      const refactor = () => {
        refactorNotice();
        refactorElectiveDatagrid();
      };
      refactor();
      document.addEventListener("DOMContentLoaded", refactor);
    }
    function registerCloseContextMenuOnPage() {
      const closeContextMenu = () => {
        page.ContextMenu.closeAllContextMenus();
        document.removeEventListener("click", closeContextMenu);
      };
      document.addEventListener("click", closeContextMenu);
    }
    function initializeBatchDownload() {
      const url = window.location.href;
      if (!/^https:\/\/course\.pku\.edu\.cn\/webapps\/blackboard\/content\/listContent\.jsp/.test(url)) {
        return;
      }
      console.log("[PKU Art] initializeBatchDownload() initialized at " + ( new Date()).toLocaleString());
      function extractFileLinks(container) {
        const links = [];
        const anchors = container.querySelectorAll("a[href]");
        anchors.forEach((anchor) => {
          const href = anchor.getAttribute("href");
          if (href && href.includes("/bbcswebdav/")) {
            let fileName = decodeURIComponent(href.split("/").pop());
            if (fileName.includes("?")) {
              fileName = fileName.split("?")[0];
            }
            const linkText = anchor.textContent.trim();
            if (linkText && !linkText.includes("http") && linkText.length < 100) {
              const extMatch = fileName.match(/\.[a-zA-Z0-9]+$/);
              if (extMatch && !linkText.match(/\.[a-zA-Z0-9]+$/)) {
                fileName = linkText + extMatch[0];
              } else if (linkText.match(/\.[a-zA-Z0-9]+$/)) {
                fileName = linkText;
              }
            }
            links.push({
              url: href.startsWith("http") ? href : `https://course.pku.edu.cn${href}`,
              name: fileName
            });
          }
        });
        return links;
      }
      function downloadSingleFile(fileUrl, fileName) {
        return new Promise((resolve, reject) => {
          if (typeof _GM_download === "function") {
            _GM_download({
              url: fileUrl,
              name: fileName,
              onerror: (err) => {
                console.error(`[PKU Art] GM_download 失败: ${fileName}`, err);
                reject(err);
              },
              onload: () => {
                resolve();
              },
              ontimeout: () => {
                reject(new Error("下载超时"));
              }
            });
          } else {
            const link = document.createElement("a");
            link.href = fileUrl;
            link.download = fileName;
            link.target = "_blank";
            document.body.appendChild(link);
            link.click();
            document.body.removeChild(link);
            resolve();
          }
        });
      }
      async function downloadFiles(files, statusElement) {
        if (files.length === 0) {
          alert("没有找到可下载的文件");
          return;
        }
        const total = files.length;
        let completed = 0;
        let errors = 0;
        const fileNameCount = {};
        statusElement.textContent = `下载中: 0/${total}`;
        for (const file of files) {
          let fileName = file.name;
          if (fileNameCount[fileName]) {
            const ext = fileName.lastIndexOf(".");
            if (ext > 0) {
              fileName = `${fileName.substring(0, ext)}_${fileNameCount[fileName]}${fileName.substring(ext)}`;
            } else {
              fileName = `${fileName}_${fileNameCount[fileName]}`;
            }
            fileNameCount[file.name]++;
          } else {
            fileNameCount[file.name] = 1;
          }
          try {
            await downloadSingleFile(file.url, fileName);
            completed++;
          } catch (error) {
            console.error(`[PKU Art] 下载失败: ${fileName}`, error);
            errors++;
            completed++;
          }
          statusElement.textContent = `下载中: ${completed}/${total}`;
          if (completed < total) {
            await new Promise((r) => setTimeout(r, 300));
          }
        }
        if (errors > 0) {
          statusElement.textContent = `完成 (${errors}个失败)`;
        } else {
          statusElement.textContent = "下载完成";
        }
        setTimeout(() => {
          statusElement.textContent = "批量下载";
        }, 3e3);
      }
      function createDownloadButton(text, onClick) {
        const button = document.createElement("button");
        button.className = "PKU-Art pku-art-batch-download-btn";
        button.innerHTML = `${downloadIcon}<span class="pku-art-batch-download-text">${text}</span>`;
        button.addEventListener("click", (e) => {
          e.preventDefault();
          e.stopPropagation();
          const textSpan = button.querySelector(".pku-art-batch-download-text");
          if (textSpan.textContent.includes("下载中") || textSpan.textContent === "下载完成") {
            return;
          }
          onClick(textSpan);
        });
        return button;
      }
      function initButtons() {
        const contentItems = document.querySelectorAll("#content_listContainer > li");
        contentItems.forEach((item) => {
          if (item.querySelector(".pku-art-batch-download-btn")) {
            return;
          }
          const files = extractFileLinks(item);
          if (files.length === 0) {
            return;
          }
          const btn = createDownloadButton("批量下载", (statusEl) => {
            downloadFiles(files, statusEl);
          });
          const itemDiv = item.querySelector(".item");
          if (itemDiv) {
            itemDiv.appendChild(btn);
          }
        });
        const pageTitleDiv = document.querySelector("#pageTitleDiv");
        if (pageTitleDiv && !pageTitleDiv.querySelector(".pku-art-batch-download-btn")) {
          const allFiles = extractFileLinks(document.querySelector("#content_listContainer") || document.body);
          if (allFiles.length > 0) {
            const btn = createDownloadButton("下载全部", (statusEl) => {
              downloadFiles(allFiles, statusEl);
            });
            btn.classList.add("pku-art-download-all-btn");
            pageTitleDiv.appendChild(btn);
          }
        }
      }
      if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initButtons);
      } else {
        initButtons();
      }
      const observer = new MutationObserver(() => {
        initButtons();
      });
      const startObserver = () => {
        const contentList = document.querySelector("#content_listContainer");
        if (contentList) {
          observer.observe(contentList, { childList: true, subtree: true });
        }
      };
      if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", startObserver);
      } else {
        startObserver();
      }
    }

    const safeRun = (label, fn) => {
      try {
        const result = fn();
        if (result && typeof result.catch === "function") {
          result.catch((err) => {
            console.warn(`[PKU Desktop] PKU-Art async feature ${label} error:`, err);
          });
        }
      } catch (err) {
        console.warn(`[PKU Desktop] PKU-Art feature ${label} error:`, err);
      }
    };

    // On onlineroomse player iframe, hook XHR immediately before player SPA fetches video metadata
    if (host === "onlineroomse.pku.edu.cn") {
      safeRun("initializeDirectDownload", initializeDirectDownload);
      return;
    }

    const runDomFeatures = () => {
      if (host === "iaaa.pku.edu.cn") {
        safeRun("refactorIaaaPage", refactorIaaaPage);
        return;
      }
      if (host === "course.pku.edu.cn") {
        safeRun("initializeLogoNavigation", initializeLogoNavigation);
        safeRun("ensureSidebarVisible", ensureSidebarVisible);
        safeRun("fixVideoPlayLayout", fixVideoPlayLayout);
        safeRun("removeCourseSerialNumbers", removeCourseSerialNumbers);
        safeRun("redirectGlobalMoreLink", redirectGlobalMoreLink);
        safeRun("enableDirectOpenLinks", enableDirectOpenLinks);
        safeRun("initializeBatchDownload", initializeBatchDownload);
        return;
      }
      if (host === "elective.pku.edu.cn") {
        safeRun("initializeLogoNavigation", initializeLogoNavigation);
        safeRun("manageElectiveCourseQueryForm", manageElectiveCourseQueryForm);
        safeRun("refactorElectiveFaqPage", refactorElectiveFaqPage);
        safeRun("refactorElectivePlanPage", refactorElectivePlanPage);
        safeRun("refactorElectiveWorkPage", refactorElectiveWorkPage);
        safeRun("refactorElectiveCourseQueryPage", refactorElectiveCourseQueryPage);
        safeRun("refactorElectiveSupplementPage", refactorElectiveSupplementPage);
      }
    };

    if (document.readyState === "loading") {
      document.addEventListener("DOMContentLoaded", runDomFeatures, { once: true });
    } else {
      runDomFeatures();
    }
  }

  runPkuArtFeatures();
})();
