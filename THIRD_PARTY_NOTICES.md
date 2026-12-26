# Third-Party Notices & Attributions

PKU Desktop is distributed under the **GNU General Public License v3.0 (GPL-3.0)** (see [LICENSE](./LICENSE)).
This project incorporates or builds upon the following third-party works and open-source components:

---

## 1. PKU-Art (GPL-3.0)

- **Upstream Project**: [zhuozhiyongde/PKU-Art](https://github.com/zhuozhiyongde/PKU-Art)
- **Author**: Arthals (`zhuozhiyongde`)
- **Version Referenced**: v2.6.27
- **License**: GNU General Public License v3.0 (`GPL-3.0`)
- **Derived Files in This Repository**:
  - `Assets/pku_art_styles.js`
  - `Assets/pku_art_features.js`
  - `Assets/pku-art-icons/*.svg`
- **Summary of Modifications for PKU Desktop**:
  - Split into a two-stage desktop WebView2 engine: Stage 1 (zero-flash `DocumentCreated` CSS router) and Stage 2 (decoupled DOM and download enhancements).
  - Removed redundant webpage theme toggle buttons, `ThemeManager`, favicon observers, and unused `sessionStorage` JWT writes; wired live dark/light theme synchronization directly to the native WPF client shell.
  - Localized SVG icon assets onto a local WebView2 virtual host (`https://pku-art-icons.local/`) to eliminate external CDN latency, with strict origin checks on cross-frame theme messages.

## 2. SVG Icon Assets (Bundled via PKU-Art)

The SVG icons under `Assets/pku-art-icons/` originate from PKU-Art and include icons sourced from open icon collections:

- **MingCute Icon** by MingCute Design — [Richard9394/MingCute](https://github.com/Richard9394/MingCute) (Apache-2.0)
- **System UIcons** by Corey Ginnivan — [CoreyGinnivan/system-uicons](https://github.com/CoreyGinnivan/system-uicons) (Unlicense)
- **Hugeicons Free** — `resize.svg`, `resize_dark.svg`
- **Peking University Emblem SVG** (`PKU_Logo.svg`, `PKU_Logo_Dark.svg`): Used strictly for visual styling of official Peking University campus web pages (`course.pku.edu.cn`, `iaaa.pku.edu.cn`, etc.) inside the user's browser view. All trademark rights belong to Peking University.

## 3. Home Page Artwork

- `Assets/pku_home.jpg`: Custom AI-generated illustration of Weiming Lake and Boya Pagoda created specifically for PKU Desktop's offline native Home view. Users may replace it with any local image via Settings or drag-and-drop.

## 4. Runtime & NuGet Dependencies

- **Microsoft.Web.WebView2** — Microsoft Corporation (BSD-style / WebView2 SDK License, NuGet package)
- **xUnit.net** (`PKUDesktop.Tests`) — .NET Foundation (Apache-2.0)
