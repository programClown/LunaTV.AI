# LunaTV.AI

用一句话找片、开播的桌面影视客户端。当前版本：`0.0.1`。

界面按「左侧 Logo + 历史记录 + 配置入口，主区一个搜索框」组织：中间那句自然语言会先被 AI 解析成检索意图（片名 / 类型 / 是否直接开播），再交给影片源检索，命中后把片源地址交给外部播放器。

## 技术栈

- .NET 10 / Avalonia 12 / TKCode.Arc（组件与主题）
- CommunityToolkit.Mvvm（属性与命令源生成）
- 无数据库，配置与历史都是本地 JSON

## 功能

| 模块 | 说明 |
| --- | --- |
| AI 解析 | OpenAI 兼容接口（DeepSeek / 通义 / 中转站均可）。未填 Key 时自动退回本地规则解析，完全离线可用 |
| 影片源 | 自定义 HTTP API，路径模板 + JSON 字段映射全部可配；未配置时用内置示例片单 |
| 播放 | 调用外部播放器（PotPlayer / mpv / VLC…），支持参数模板；未配置则用系统默认方式打开 |
| 历史记录 | 播放即写入左栏，点一下继续播放；可清空，最多保留 40 条 |
| 配置 | 设置抽屉内分 AI / 影片源 / 播放器 / 行为 四组，保存即生效 |

## 运行

```powershell
dotnet build -c Debug
dotnet run --project src/LunaTV.AI
```

发布（可选 Native AOT）：

```powershell
dotnet publish src/LunaTV.AI -c Release -p:PublishAot=true
```

## 配置说明

配置文件：`%AppData%\LunaTV.AI\config.json`（历史在 `history.json`，设置页有「打开本地配置目录」）。

### AI

- `AiBaseUrl`：接口根地址，例如 `https://api.deepseek.com/v1`。程序会自动补 `/chat/completions`
- `AiApiKey`：Bearer Key
- `AiModel`：模型名，例如 `deepseek-chat`

模型被要求只返回一个 JSON：

```json
{ "reply": "…", "keyword": "…", "genre": "科幻", "autoPlay": false }
```

解析失败、超时、鉴权失败都会静默回退到本地规则，不会卡住界面。

### 影片源（自定义 API）

假设你的接口是：

```
GET https://your-server/api/search?query=诺兰&page=1
```

返回：

```json
{
  "results": [
    {
      "id": "tt0133093",
      "title": "星际穿越",
      "cover": "https://img.example.com/interstellar.jpg",
      "url": "https://cdn.example.com/interstellar.mp4",
      "year": 2014,
      "rating": 9.4,
      "genre": "科幻",
      "description": "……",
      "director": "克里斯托弗·诺兰"
    }
  ]
}
```

对应配置：

| 配置项 | 值 |
| --- | --- |
| 接口根地址 | `https://your-server/api` |
| 搜索路径模板 | `/search?query={q}&page={page}` |
| 结果数组路径 | `results` |
| 字段映射 | `id / title / cover / url / year / rating / genre / description / director` |

要点：

- `{q}`、`{page}` 是占位符，`{q}` 会自动 URL 编码
- 结果数组路径支持嵌套：`data.list`
- 字段名支持嵌套：`images.large`
- 封面字段若返回对象（`{"url": "..."}`），会自动取 `url / src / large / poster / image`
- 鉴权可用「请求头名 / 请求头值」透传，例如 `X-Api-Key`
- 缺 `title` 的条目会被跳过；缺 `url` 仍可展示，但播放时会提示没有片源

### 外部播放器

- 播放器路径：可执行文件全路径，留空则调用系统默认方式打开片源地址
- 启动参数模板：默认 `"{url}"`，可用 `{url}` 与 `{title}`

### 内置播放器（默认）

- 基于仓库内的 `src/LibMPV`（mpv OpenGL 渲染）实现，关闭「在应用内播放器里播放」开关即可退回外部播放器
- 窗口：无边框 1280×720；**四边 + 四角八向拖拽缩放**（右下角有斜线提示），标题区按住可**拖动窗口**，右上角关闭
- 快捷键：空格 播放/暂停、← → ±10 秒、↑ ↓ 音量 ±5、M 静音、F 全屏、Esc 退出全屏 / 关闭播放器、**F1 或 ? 显示/隐藏快捷键面板**
- 快捷键提示：顶栏 `?` 按钮或按 F1 打开居中面板，列出全部键位与鼠标操作，点空白或再按 F1 关闭
- 鼠标：进度条与音量条可拖拽（松手才 seek）；双击画面切换全屏；控制层 2.6 秒自动隐藏，鼠标移动即恢复；顶栏（标题 / 状态 / `?` / 关闭）常驻不隐藏
- 命令行直达：`LunaTV.AI.exe --play "<片源地址或本地文件>"`
- 运行库：`src/LibMPV/LibMpv.Avalonia/win-x64/libmpv-2.dll` 会随构建复制到输出目录

#### 网络片源（含加密 HLS）为什么能直接播

`LoadFile` 就是普通的 mpv 加载命令，`https://` 地址和本地文件走同一套流程，mpv 自己处理 TLS 与
HLS 的 AES-128 解密，不需要任何外部代理。

唯一要注意的是**别在加载途中再补一发 `loadfile`**：网络源（尤其要额外拉 `key.key` 的 HLS）首次打开
可能需要好几秒，此时若因"超时"再次下发加载命令，会打断正在进行的 TLS 握手，日志里表现为
`tls: Unknown error` + `Unable to open key file`，看上去像是 TLS 不支持，实际是自己把连接掐了。

因此 `MpvPlayerWindowModel` 的加载看门狗只在 **mpv 上下文被重建**时才重试
（`_loadingContext` 与当前 `Mpv` 不一致才重置 `_loading`），同一个上下文里一律耐心等待，
由 `FileLoaded` / `EndFile` 来结束加载态。

### 播放状态对外传递（方便入库）

- `Models/PlaybackSnapshot.cs`：一次快照，含媒体 Id / 标题 / 地址 / 位置 / 总时长 / 进度(0~1) / 音量 / 静音 / 暂停 / 是否播完 / 倍速 / 时间
- `Services/IPlaybackSink.cs`：唯一落库接口 `SaveAsync(PlaybackSnapshot)`，换成 SQLite / 服务端只需实现它并替换 DI 注册
- 默认实现 `HistoryPlaybackSink`：写回 `history.json`，3 秒节流，历史里没有该条目时自动补一条；同时记录音量与静音状态
- `MpvPlayerWindowModel` 还暴露 `StateChanged`（每秒一次）与 `Completed`（播完）事件，宿主可直接订阅
- `ViewModels` 中的属性（`PositionSeconds / DurationSeconds / ProgressPercent / Volume / IsPaused / StateText` 等）全部可绑定

## 目录结构

```
src/LunaTV.AI/
├── Models/        Movie / HistoryItem / AppConfig / PlaybackSnapshot
├── Services/      AiService / LocalIntentParser / HttpMovieSource / DemoMovieSource
│                  ExternalPlayerService / EmbeddedPlayerService / HistoryPlaybackSink / StorageService
├── ViewModels/    MainViewModel / MpvPlayerWindowModel
├── Views/         MainWindow.axaml / PlayerView.axaml（独立播放控件）/ MpvPlayerWindow.axaml（窗口外壳）
└── Converters/    海报渐变、首字、相对时间、年份
```

## 已知边界

- 内置播放器已回写进度与音量；外部播放器模式无法回读播放进度，历史里的进度字段会停留在上次应用内播放的位置
- 未接入海报图网络加载，封面用「片名渐变 + 首字」占位
- AI 控制覆盖：检索意图、类型过滤、是否开播；播放内的暂停 / 跳转等控制目前由播放器界面与快捷键完成
