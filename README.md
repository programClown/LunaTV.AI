# LunaTV.AI

一句话找片、点开就看的桌面影视客户端。说得含糊也能搜：「找一部诺兰的科幻片」「来点轻松的喜剧」「琅琊榜」——AI 先把它拆成检索意图，再并发查几十个苹果 CMS 片源，结果直接在你的窗口里以海报墙铺开，选中剧集就能播或下载。

Windows · .NET 10 · Avalonia 12 · TKCode.Arc · 内置 mpv

## 它有什么

| 能力          | 说明                                                                                                                                   |
| ------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| 自然语言找片  | 接 OpenAI 兼容接口（DeepSeek / 通义 / 中转站都可）。没填 Key 时自动退回本地规则解析，完全离线可用                                      |
| 多源聚合搜索  | 内置公共订阅（默认 60+ 个苹果 CMS v10 源），8 路并发、每源最多 3 页、单源 8 秒死线；按标题相关性过滤掉跑偏的结果，单个源挂掉不影响整体 |
| 海报墙 + 分页 | 封面从网络实时拉取（豆瓣图带 Referrer 绕防盗链，自动换大图），一页 16 部，底部翻页条，滚回顶部                                         |
| 内嵌详情页    | 评分 / 年份 / 类型 / 地区 / 导演 / 演员 / 片源 + 纯文本简介 + 剧集网格，点集数即选中，再播放或下载                                     |
| 语音输入      | 点麦克风说一句，输入框变成波浪条「请说话，我在听…」，30 秒没声音自动退出；识别结果直接触发搜索                                        |
| 内置播放器    | 基于仓库内 LibMPV（mpv OpenGL 渲染），无边框窗口、八向缩放、进度条拖拽、2.6 秒自动隐藏控制层、快捷键提示面板                           |
| 下载中心      | 调 N_m3u8DL-RE + ffmpeg 拉 HLS/直链，1~5 并发、实时进度/速度、失败重试、打开目录，任务持久化到 SQLite                                  |
| 播放记录      | SQLite 存储，3 秒节流回写进度与音量，一键续播；旧版 `history.json` 首次启动自动导入                                                  |
| 明暗主题      | Luna 色板写进 Arc 设计令牌（浅/深各一套），标题栏与设置页的 `ThemeSwitcher` 一点即时全局换肤，选择写回 `config.json`            |

界面全部由 TKCode.Arc 组件搭成：`Sidebar` 负责导航（可折叠成图标导轨）、`Card` 做海报、`Pagination` 翻页、`PageHeader` 做页头，输入、开关、进度、徽章、空态也都用 Arc 的那一套，配色只走设计令牌，深浅主题交给 Arc 自己算。

## 截图

**明暗两套主题**——同一套布局，配色与卡片描边整体切换。

|                  发现页 · 深色                  |                   发现页 · 浅色                   |
| :-----------------------------------------------: | :------------------------------------------------: |
| ![深色发现页](docs/screenshots/discover-dark.jpg) | ![浅色发现页](docs/screenshots/discover-light.jpg) |

|                 详情页 · 深色                 |                  详情页 · 浅色                  |
| :---------------------------------------------: | :----------------------------------------------: |
| ![深色详情页](docs/screenshots/detail-dark.jpg) | ![浅色详情页](docs/screenshots/detail-light.jpg) |

**搜索结果分页**：一页 16 部，底部居中显示 `‹ 上一页 / 1 / 3 / 下一页 ›`，翻页后自动回到列表顶部。

![搜索结果分页](docs/screenshots/search-paging.jpg)

**语音输入**：点麦克风，输入框换成蓝色波浪条与「请说话，我在听…」；30 秒没声音自动退出并提示。

![语音输入](docs/screenshots/voice-input.jpg)

**下载中心**：粘贴 m3u8 / mp4 直链即可入队，标题留空自动取链接里的名字；下方是带进度、速度、成品路径的任务卡。

![下载中心](docs/screenshots/downloads.jpg)

## 快速开始

需要 Windows 10/11 与 .NET 10 SDK。

```powershell
git clone <repo> && cd LunaTV.AI
dotnet build LunaTV.AI.slnx -c Debug
dotnet run --project src/LunaTV.AI
```

### 打包发行版

`build/pack.ps1` 一条命令产出可直接分发的目录与 zip，默认 Native AOT：

```powershell
.\build\pack.ps1                      # AOT，产物在 dist\
.\build\pack.ps1 -Portable            # 便携版：数据存 exe\data，整目录拷走即迁移
.\build\pack.ps1 -Mode jit            # 框架依赖版（目标机需装 .NET 10 运行时）
.\build\pack.ps1 -Runtime win-arm64   # 交叉编译 ARM64
.\build\pack.ps1 -SkipZip             # 只出目录
```

产物是 `dist\LunaTV.AI-<版本>-<运行时>-<模式>[-portable]\` 与同名 `.zip`，版本号取自 `Directory.Build.props` 的 `Version`。
脚本会先关掉运行中的实例、清掉上一次产物，再把 `src\tools\win64` 里的 `N_m3u8DL-RE.exe` / `ffmpeg.exe` / 依赖 dll
复制到发布目录的 `tools\win64`（程序运行时按这个路径探测下载器），最后附上 README 与 LICENSE。

`-Portable` 在 exe 旁边生成 `portable.txt`：程序启动时检测到这个文件就用 `data\` 存 `config.json` / `sources.json` / `luna.db`，
不写 `%AppData%`，删掉它即回到常规模式。AOT 产物自带运行时，解压即可运行，目标机不需要装 .NET。

Native AOT 需要 Visual Studio 的 C++ 桌面工具链（MSVC 链接器 + Windows SDK）。脚本会自己在
`C:\`、`D:\` 下的 Visual Studio 目录里找 MSVC 与 Windows SDK 并挂好 `PATH` / `LIB` / `INCLUDE`，
因此装在非默认盘（例如 `D:\Program Files\Microsoft Visual Studio`）也能直接跑。

手工发布时注意用 `BuildAot` 而不是 `PublishAot`——后者是全局属性，会传到引用的 `netstandard2.0` 库并报 NETSDK1207：

```powershell
# Native AOT
dotnet publish src/LunaTV.AI/LunaTV.AI.csproj -c Release -r win-x64 --self-contained -p:BuildAot=true -p:IlcUseEnvironmentalTools=true
# 框架依赖（JIT）
dotnet publish src/LunaTV.AI/LunaTV.AI.csproj -c Release -r win-x64 --self-contained
```

命令行直达播放（跳过界面，直接开内置播放器）：

```powershell
LunaTV.AI.exe --play "https://example.com/movie.m3u8"
LunaTV.AI.exe --play "D:\movie.mp4"
```

## 界面一览

左侧 236px 导航：品牌、**发现 / 播放记录 / 下载中心 / 设置**，下方三行状态（源数、播放器模式、AI 模式），底部主题卡与版本号；右侧是页面容器，窗口用 `ArcWindow` 外壳、标题栏右侧放主题按钮。

- **发现**：搜索框 + 四个推荐词，下面是「最新上架」或搜索结果海报墙；点卡片进详情页，不再直接外跳播放。
- **播放记录**：每条带封面、标题、类型、上次看的时间，右侧「继续看 / 删除」；顶部「清空」。
- **下载中心**：顶部粘贴框 + 标题 + 并发数 + 保存目录 + 更换目录 / 清除已完成；下面是任务列表与底部状态统计（进行中 / 排队 / 已完成 / 失败）。
- **设置**：外观、片源、播放器、下载、AI、行为、数据七张卡，右上角「保存」即写盘生效。

## 配置

配置文件：`%AppData%\LunaTV.AI\config.json`（设置页「打开配置目录」）。所有字段都可留空用默认值。

### AI 解析

| 字段          | 默认                            | 说明                                                       |
| ------------- | ------------------------------- | ---------------------------------------------------------- |
| `AiBaseUrl` | `https://api.deepseek.com/v1` | OpenAI 兼容根地址，程序自动补 `/chat/completions`        |
| `AiApiKey`  | 空                              | Bearer Key；为空时走本地规则，状态栏显示「AI · 本地模式」 |
| `AiModel`   | `deepseek-chat`               | 模型名                                                     |

模型被要求只吐一个 JSON：`{"reply","keyword","genre","autoPlay"}`——一句回应、检索核心词、类型过滤、是否直接开播。解析失败、超时（35 秒）、鉴权失败都会静默回退本地规则，不卡界面。

### 片源

```jsonc
// sources.json：{"subscribedAt", "subscriptionUrl", "sources": [ 下面这种单项 ]}
// 也可以手动加源，isCustom=true 的项不会被订阅更新清掉
{
  "key": "example.com/api.php/provide/vod",
  "name": "示例资源",
  "apiUrl": "https://example.com/api.php/provide/vod",
  "detailUrl": "https://example.com",
  "isAdult": false,
  "enabled": true,
  "isCustom": true
}
```

- **订阅地址** `SourceSubscriptionUrl`。返回格式是 LibreTV 风格：

  ```json
  { "api_site": { "host-key": { "name": "源名", "api": "https://.../api.php/provide/vod", "detail": "https://..." } } }
  ```
- 只支持 **苹果 CMS v10（MacCMS）`provide/vod` 接口**：`ac=detail` 详情、`wd=` 搜索、`t=` 分类、`pg=` 分页。
- `SearchPagesPerSource`（默认 3）控制每个源抓几页；一次搜索最多保留 300 条，界面按 16 条一页翻。

### 播放器

| 字段                  | 默认        | 说明                                               |
| --------------------- | ----------- | -------------------------------------------------- |
| `UseEmbeddedPlayer` | `true`    | 开：内置 mpv 窗口；关：交给外部播放器              |
| `PlayerPath`        | 空          | 外部播放器可执行文件全路径；留空用系统默认关联打开 |
| `PlayerArgs`        | `"{url}"` | 参数模板，支持 `{url}` 与 `{title}`            |

内置播放器快捷键：空格 播放/暂停、`←/→` ±10 秒、`↑/↓` 音量 ±5、`M` 静音、`F` 全屏、`Esc` 退出全屏或关窗、`F1` 或 `?` 呼出快捷键面板。鼠标：进度条与音量条松手才 seek，双击画面切全屏，控制层 2.6 秒无操作自动隐藏。

网络片源（含加密 HLS）直接交给 mpv，`loadfile` 一条命令搞定，TLS 与 AES-128 解密都由 mpv 自己处理。加载中**不会**重复下发 `loadfile` 打断正在握手的连接——看门狗只在 mpv 上下文重建时重试。

### 下载

| 字段                       | 默认  | 说明                                                                     |
| -------------------------- | ----- | ------------------------------------------------------------------------ |
| `MaxConcurrentDownloads` | `5` | 同时下载数，1~5                                                          |
| `DownloadDirectory`      | 空    | 成品目录；空则 `%USERPROFILE%\Videos\LunaTV`                           |
| `DownloadToolPath`       | 空    | `N_m3u8DL-RE.exe` 路径；空则先找运行目录，再找仓库 `src/tools/win64` |

附带 `ffmpeg.exe` 与 `N_m3u8DL-RE.exe` 放在仓库 `src/tools/win64`；运行时先找输出目录下的 `tools/win64`，找不到再回落到仓库路径，也可以在设置里直接指定。

### 行为与外观

| 字段             | 默认      | 说明                                                                                 |
| ---------------- | --------- | ------------------------------------------------------------------------------------ |
| `Theme`        | `Dark`  | `Dark` / `Light`，标题栏按钮切换并即时写盘；启动时先按它铺色再建窗口，避免首帧闪 |
| `SaveHistory`  | `true`  | 关掉后不写播放记录                                                                   |
| `AutoPlayOnAi` | `false` | 开着时，AI 搜索出结果就直接播第一条（「说一句就放」的用法）                          |

## 数据目录

全部在 `%AppData%\LunaTV.AI`：

| 文件             | 内容                                                 |
| ---------------- | ---------------------------------------------------- |
| `config.json`  | 上表所有配置                                         |
| `sources.json` | 片源清单（订阅合并后 + 自定义源 + 启用状态）         |
| `luna.db`      | SQLite：`history` 与 `downloads` 两张表          |
| `history.json` | 旧版 JSON 记录，仅在首次启动时导入一次，之后不再读写 |

## 依赖

Avalonia 12.2.0、TKCode.Arc 1.3.2-preview.8、CommunityToolkit.Mvvm 8.4.2、Microsoft.Data.Sqlite 10.0、System.Speech 8.0、NAudio 2.2；`Avalonia.Controls.ItemsRepeater` 固定 12.0.0（12.2.0 线没有该包）。

## 项目结构

```
src/
├── LunaTV.AI/                     # 界面与业务装配
│   ├── Program.cs / App.axaml     # Arc 外观、DI 注册、启动期配色
│   ├── Views/                     # MainWindow、Discover、MovieDetail、History、Downloads、Settings、Player
│   ├── ViewModels/                # MainViewModel（搜索/分页/详情/语音）、DownloadsViewModel、MpvPlayerWindowModel
│   ├── Services/                  # AiService、LocalIntentParser、MovieMapper、DownloadService、
│   │                              # EmbeddedPlayerService / ExternalPlayerService / PlayerRouter、
│   │                              # HistoryPlaybackSink、SpeechInputService
│   ├── Controls/                  # RemoteImage（网络封面）、ProgressStrip、VoiceWave
│   ├── Theming/LunaPalette.cs      # DarkLuna / LightLuna 令牌，运行期换肤
│   ├── Interop/ClientHitTest.cs   # Win32 子类化，让标题栏里的自定义按钮能收到点击
│   └── Assets/                    # lunatv.png / lunatv.ico
├── LunaTV.AI.Cinema/              # 片源与检索：Cms 客户端与解析、搜索聚合、详情、订阅、标题匹配
├── LunaTV.AI.Storage/             # SQLite 历史与下载、JSON 配置、旧数据导入、路径约定
├── LibMPV/                        # mpv OpenGL 渲染封装（win-x64 libmpv-2.dll 随构建复制）
└── tools/win64/                   # N_m3u8DL-RE.exe + ffmpeg.exe
```

## 已知边界

- **只支持苹果 CMS v10 的 `provide/vod` 接口**；别家格式的 API 得自己转一层。
- 搜索结果强依赖公共源，源站改域名、加验证或限流时，那一条只会超时丢掉，不会拖住整页。
- 外部播放器模式无法回读播放进度，历史里的进度会停留在上次应用内播放的位置。
- 语音输入依赖 Windows 自带的语音识别组件（需在系统设置里装「语音识别」语言包），非 Windows 平台直接提示不支持。
- 封面走内存缓存（256 张）与请求去重，断网或图床失效时退化为「片名首字 + 渐变」占位。
- 主题切换是自建的调色板，Arc 内置控件里个别状态色仍来自 Arc 自身主题，浅色下与 Luna 令牌可能有细微色差。

## 许可

MIT，见 [LICENSE](LICENSE)。

## 声明

本项目只做片源索引与播放地址的聚合，不存储、不分发任何影视内容；片源均来自第三方公开接口，内容版权归各自站方所有。请自行确认所看内容在所在地的合法性，仅用于个人学习与技术交流。
