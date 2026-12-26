# PKU Desktop · 北京大学桌面客户端

> **免责声明**：本项目为**非官方**社区开源桌面客户端，与北京大学官方无任何隶属或授权关系。所有校内网站服务、商标及校徽标识归北京大学及相关权利人所有。

基于 **.NET 8 WPF + Microsoft Edge WebView2** 构建的 Windows 原生北京大学校园集成桌面工作台，将常用校内服务聚合到统一的现代化圆角窗口中，支持 **0ms LRU 模块瞬切、深浅色全局实时同步、内置零闪烁 PKU-Art 美化引擎**，以及基于 **Windows 凭据管理器** 的安全自动填表。

---

## 核心特性

- **纯净离线主页**：默认启动为本地原生 WPF「主页」（未名湖与博雅塔插画），启动零网络请求、不自动触发任何站点登录；支持右键菜单或直接拖入图片更换主页背景。
- **高频校内服务集成**：内置校内门户（直达信息服务）、教学网、博雅云学堂、思政实践、北大网盘、北大邮箱、校园网关、选课网、图书馆、北大树洞，并可在「管理站点」中自由增删、排序、编辑。
- **LRU 内存瞬切与子标签页**：保留最近访问的 1–5 个模块在内存中（默认 3 个），左侧带绿点提示，点击 **0ms 瞬切无白屏**；单模块内打开的弹窗自动归组为顶部子标签页，无弹窗时自动隐藏。
- **内置双阶段 PKU-Art 美化引擎**：针对教学网（`course.pku.edu.cn`）、选课网（`elective.pku.edu.cn`）、IAAA 认证页（`iaaa.pku.edu.cn`）与课程录播（`onlineroomse.pku.edu.cn`），在 `DocumentCreated` 阶段完成零闪烁样式注入，本地虚拟主机（`https://pku-art-icons.local/`）托管 51 枚 SVG 图标，无外部 CDN 等待；完整保留课程编号清理、课件直开/批量下载与录播下载增强。
- **全栈深浅色同步**：一键切换深色（极深曜炭黑）与浅色（北大红极简白），实时联动 Win11/Win10 原生 DWM 标题栏、WPF 控件、PKU-Art 页面、树洞原生主题、图书馆官方原版布局色彩适配以及 Chromium 原生 C++ AutoDarkMode（CDP `Emulation.setAutoDarkModeOverride`）。
- **Win32 原生圆角卡片与精致壳层**：内容区采用悬浮圆角卡片配合 Win32 `SetWindowRgn` 精确裁切宿主窗口，支持窄屏自动折叠与手动收起侧边栏、系统托盘常驻、单实例唤醒防冲突。
- **安全凭据与校园直连**：
  - 账号密码通过 Win32 `advapi32.dll` 加密写入 **Windows 凭据管理器**，不落地明文配置文件；自动填表严格校验 `https:` 协议、默认端口及域名白名单，且默认**仅填充不自动提交**（遇到验证码自动暂停并聚焦）。
  - 内置「校园直连模式」（`--no-proxy-server`），避免本机代理干扰校园网页面；非校园网用户可在设置中关闭该选项以复用系统代理。

---

## 运行环境要求

- **操作系统**：Windows 10 / Windows 11 (x64)
- **运行时**：
  - [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)（框架依赖发布版必需）
  - [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（Windows 11 已预装）

---

## 构建与运行

```powershell
# 1. 克隆仓库
git clone https://github.com/LA-ao1/pku-desktop.git
cd pku-desktop

# 2. 运行单元测试
dotnet test PKUDesktop.Tests/PKUDesktop.Tests.csproj

# 3. 本地运行
dotnet run --project PKUDesktop.csproj

# 4. 发布 Release（框架依赖，体积小巧）
dotnet publish PKUDesktop.csproj -c Release -r win-x64 --no-self-contained -o publish

# （可选）发布独立运行版（无需目标机器预装 .NET 8 Runtime）
dotnet publish PKUDesktop.csproj -c Release -r win-x64 --self-contained true -o publish-standalone
```

> 发布目录中的 `Assets/pku-art-icons/*.svg` 需随 `PKUDesktop.exe` 一同分发，以确保 PKU-Art 图标零延迟离线加载。

### 命令行参数

| 参数 | 说明 |
| --- | --- |
| `--site <id>` | 启动时直接打开指定模块（如 `--site library`、`--site home`），不覆盖持久化默认启动页 |
| `--theme dark\|light` | 临时指定本次会话的深浅色主题，不覆盖配置文件 |
| `--allow-multiple` | 允许启动多个实例（默认启用单实例保护，二次启动会自动唤醒已有窗口） |

---

## 常用快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl + 1` ~ `Ctrl + 9` | 快速切换侧边栏前 9 个模块 |
| `Ctrl + L` | 呼出 / 隐藏顶部快捷地址栏（`Esc` 关闭） |
| `Ctrl + R` / `F5` | 刷新当前页面 |
| `Ctrl + W` | 关闭当前模块内的子标签页 |
| `Alt + ←` / `Alt + →` | 页面后退 / 前进 |

---

## 安全与隐私说明

- **数据完全本地化**：配置文件位于 `%LOCALAPPDATA%\PKUDesktop\config.json`，WebView2 独立会话目录位于 `%LOCALAPPDATA%\PKUDesktop\webview2_profile`，本应用不含任何遥测、统计或第三方上报代码。
- **凭据存储边界**：IAAA 账号与密码写入当前 Windows 用户的系统凭据管理器（`CRED_PERSIST_LOCAL_MACHINE`）。请注意，同一 Windows 登录账户下的其他本机进程具备系统级权限读取该用户凭据库；如使用公共电脑，请勿保存凭据或离开前在设置中清除凭据与 Cookie。
- **HTTPS 域名白名单**：自动填表仅在 `https://iaaa.pku.edu.cn` 触发；手动一键填表（⚡）仅放行 `https://iaaa.pku.edu.cn`、`https://its.pku.edu.cn` 与 `https://mail.pku.edu.cn`，且在注入前与脚本内部双重校验 `https:` 协议和域名。

---

## 项目结构

```text
├── App.xaml / App.xaml.cs          # 应用入口、全局样式、单实例保护与异常/关机处理
├── Assets/                         # 图标、主页插画与内置双阶段 PKU-Art 脚本
├── Controls/
│   ├── HomePageView.cs             # 纯净原生 WPF 主页与自定义背景管理
│   ├── ModuleWorkspace.cs          # 模块会话与 LRU 缓存管理器
│   └── WebPageHost.cs              # WebView2 封装、脚本注入、CDP 暗色与弹窗处理
├── Models/
│   ├── AppConfig.cs                # 配置持久化、版本迁移与 URL 校验
│   └── StartupOptions.cs           # 启动参数解析
├── Services/
│   ├── CredentialStore.cs          # Windows 凭据管理器 Win32 P/Invoke 封装
│   ├── NativeWindowHelper.cs       # DWM 标题栏主题与 HWND 圆角区域裁切
│   ├── PkuArtEngine.cs             # 双阶段 PKU-Art 引擎与本地虚拟主机图标路由
│   ├── ScriptEngine.cs             # 轻量防闪烁引导、站点美化与安全填表脚本生成
│   └── ThemeService.cs             # 动态资源字典深浅色主题切换
├── Views/                          # 主窗口、设置窗口、站点管理窗口
└── PKUDesktop.Tests/               # xUnit 单元测试
```

---

## 致谢与开源许可

- 教学网、选课网、IAAA 及录播页的内置美化与下载增强功能派生自 **[Arthals / PKU-Art](https://github.com/zhuozhiyongde/PKU-Art)**（v2.6.27，GPL-3.0）。详细第三方致谢与修改说明见 [THIRD_PARTY_NOTICES.md](./THIRD_PARTY_NOTICES.md)。
- 本项目遵循 **[GNU General Public License v3.0 (GPL-3.0)](./LICENSE)** 开源协议。
