using System.Text.RegularExpressions;

namespace LunaTV.AI.Services;

/// <summary>
/// 未配置模型时的本地兜底解析：用固定规则从一句话里抽类型 / 年份 / 关键词 / 是否直接播放。
/// 保证「零配置也能用」，不联网、不依赖任何外部服务。
/// </summary>
public static partial class LocalIntentParser
{
    private static readonly (string Token, string Genre)[] Genres =
    [
        ("科幻", "科幻"), ("太空", "科幻"), ("动作", "动作"), ("喜剧", "喜剧"), ("搞笑", "喜剧"),
        ("爱情", "爱情"), ("恋爱", "爱情"), ("悬疑", "悬疑"), ("推理", "悬疑"), ("恐怖", "恐怖"),
        ("惊悚", "恐怖"), ("动画", "动画"), ("动漫", "动画"), ("剧情", "剧情"), ("文艺", "剧情"),
        ("战争", "战争"), ("犯罪", "犯罪"), ("纪录", "纪录片"), ("奇幻", "奇幻"), ("家庭", "家庭"),
        ("治愈", "治愈"), ("武侠", "武侠"), ("古装", "古装"), ("历史", "历史")
    ];

    private static readonly string[] CommandPhrases =
    [
        "帮我播放", "帮我找", "帮我推荐", "我想看", "我要看", "我想找", "来一部", "来点", "给我",
        "今晚", "现在", "想看点", "看点", "点什么", "看点什么", "想看", "要看", "有点", "另外",
        "播放", "看一下", "看看", "找一部", "找点", "推荐", "有没有", "有什么", "一部",
        "片子", "电影", "影片", "的吧", "吧", "吧！", "呢", "什么", "片", "的",
        "？", "?", "。", "，", ",", "、"
    ];

    public static AiIntent Parse(string raw)
    {
        var text = (raw ?? string.Empty).Trim();
        if (text.Length == 0)
            return new AiIntent("没听到想看什么，先给你看今天的热门。", string.Empty);

        var autoPlay = text.Contains("播放") || text.Contains("打开") ||
                       text.Contains("下一部") || text.Contains("放一下") || text.Contains("直接看");

        string? genre = null;
        foreach (var (token, g) in Genres)
        {
            if (!text.Contains(token, StringComparison.Ordinal)) continue;
            genre = g;
            break;
        }

        var yearMatch = YearRegex().Match(text);
        int? year = yearMatch.Success && int.TryParse(yearMatch.Value, out var y) ? y : null;

        // 去掉命令词与语气词，剩下的当检索词。
        var keyword = text;
        foreach (var phrase in CommandPhrases.OrderByDescending(p => p.Length))
            keyword = keyword.Replace(phrase, " ", StringComparison.Ordinal);
        if (genre is not null) keyword = keyword.Replace(genre, " ", StringComparison.Ordinal);
        if (yearMatch.Success) keyword = keyword.Replace(yearMatch.Value, " ", StringComparison.Ordinal);
        keyword = WhitespaceRegex().Replace(keyword, " ").Trim();

        if (keyword.Length == 0) keyword = genre ?? string.Empty;

        var reply = keyword.Length == 0
            ? "好，我先翻一遍片库，挑几部给你。"
            : genre is not null
                ? $"收到，去片库里找『{keyword}』相关的{genre}片。"
                : $"收到，去片库里找『{keyword}』。";

        _ = year; // 本地源不按年份过滤，保留字段供上层使用
        return new AiIntent(reply, keyword, genre, autoPlay);
    }

    [GeneratedRegex(@"\b(19|20)\d{2}\s*年?")]
    private static partial Regex YearRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
