using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

/// <summary>
/// OpenAI 兼容的 Chat Completions 客户端（DeepSeek / 通义 / 各类中转站通用）。
/// 只做两件事：把自然语言解析成检索意图；做一次连通性自检。
/// 任何异常都退回本地规则解析，绝不让界面卡死。
/// </summary>
public sealed class AiService : IAIService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(35)
    };

    private const string SystemPrompt = """
        你是 LunaTV 的观影助理 Luna。用户会用口语描述想看的片子。
        请只输出一个 JSON 对象，不要输出任何解释、不要加代码块标记：
        {
          "reply": "给用户的一句中文回应，30 字以内，语气自然",
          "keyword": "用于片库检索的核心词（片名/导演/演员/题材），没有就空字符串",
          "genre": "类型过滤，取值如 科幻/动作/喜剧/爱情/悬疑/恐怖/动画/剧情/战争/犯罪/纪录片/奇幻/家庭/治愈/武侠/古装/历史；判断不出就 null",
          "autoPlay": true 或 false（用户明确说“播放/打开/直接看”某部具体片子时为 true）
        }
        今天是 2026 年。不要把“我想看”这类语气词放进 keyword。
        """;

    public async Task<AiIntent> InterpretAsync(string text, AppConfig config, CancellationToken ct = default)
    {
        if (!config.AiConfigured)
            return LocalIntentParser.Parse(text) with { UsedModel = false };

        try
        {
            var sw = Stopwatch.StartNew();
            var content = await ChatAsync(config,
                [
                    new ChatMessage("system", SystemPrompt),
                    new ChatMessage("user", text)
                ], ct);
            sw.Stop();

            var json = ExtractJson(content);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var reply = GetString(root, "reply") ?? "好，我这就去找。";
            var keyword = GetString(root, "keyword") ?? string.Empty;
            var genre = GetString(root, "genre");
            if (genre is "null" or "无" or "none") genre = null;
            var autoPlay = root.TryGetProperty("autoPlay", out var ap) &&
                           ap.ValueKind is JsonValueKind.True or JsonValueKind.False &&
                           ap.GetBoolean();

            if (keyword.Length == 0 && genre is null)
            {
                // 模型没说清要什么，回退原文当关键词
                keyword = text.Trim();
            }

            _ = sw;
            return new AiIntent(reply, keyword, genre, autoPlay, UsedModel: true);
        }
        catch
        {
            // 网络 / 鉴权 / 解析任何一环失败，都不要打断用户
            var local = LocalIntentParser.Parse(text);
            return local with
            {
                Reply = $"{local.Reply}（AI 暂时不可用，已用本地解析）"
            };
        }
    }

    public async Task<string> PingAsync(AppConfig config, CancellationToken ct = default)
    {
        if (!config.AiConfigured) return "还没填 BaseUrl 或 ApiKey，当前使用本地规则解析。";
        try
        {
            var sw = Stopwatch.StartNew();
            var answer = await ChatAsync(config,
                [new ChatMessage("user", "只回复两个字：在线")], ct, maxTokens: 16);
            sw.Stop();
            return $"连接成功 · {config.AiModel} · {sw.ElapsedMilliseconds} ms · 返回「{answer.Trim()}」";
        }
        catch (Exception ex)
        {
            return $"连接失败：{ex.Message}";
        }
    }

    private static async Task<string> ChatAsync(AppConfig config, ChatMessage[] messages, CancellationToken ct, int maxTokens = 512)
    {
        var endpoint = config.AiBaseUrl.TrimEnd('/');
        if (!endpoint.Contains("/chat/completions", StringComparison.OrdinalIgnoreCase))
            endpoint += "/chat/completions";

        var payload = JsonSerializer.Serialize(
            new ChatCompletionRequest(config.AiModel, 0.3, maxTokens, messages),
            AiJsonContext.Default.ChatCompletionRequest);

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AiApiKey);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"HTTP {(int)resp.StatusCode}: {Trim(body, 160)}");

        using var doc = JsonDocument.Parse(body);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
        return content ?? throw new InvalidOperationException("模型返回了空内容");
    }

    private static string ExtractJson(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : "{}";
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Null => null,
            _ => v.ToString()
        };
    }

    private static string Trim(string s, int max) =>
        s.Length <= max ? s : s[..max] + "…";
}
