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

## 目录结构

```
src/LunaTV.AI/
├── Models/        Movie / HistoryItem / AppConfig
├── Services/      AiService / LocalIntentParser / HttpMovieSource / DemoMovieSource / ExternalPlayerService / StorageService
├── ViewModels/    MainViewModel
├── Converters/    海报渐变、首字、相对时间、年份
└── MainWindow.axaml
```

## 已知边界

- 外部播放器模式无法回读播放进度，历史里的进度字段暂记 0
- 未接入海报图网络加载，封面用「片名渐变 + 首字」占位
- AI 控制目前覆盖：检索意图、类型过滤、是否开播；暂停 / 跳转等播放内控制需要接入可控制的播放内核（LibVLC 等）后才能做
