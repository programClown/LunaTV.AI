using System.Text;

namespace LunaTV.AI.Cinema.Search;

/// <summary>
/// 跨源的相关性判断。不同源的检索质量差异很大，经常整页返回无关条目，
/// 所以按「归一化后的标题包含关键词」过滤；多词查询要求每个词都出现。
/// </summary>
public static class TitleMatcher
{
    public static bool IsRelevant(string? title, string keyword)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(keyword)) return true;

        var normalizedTitle = Normalize(title);
        var tokens = keyword.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .Where(t => t.Length > 0);

        return tokens.All(t => normalizedTitle.Contains(t, StringComparison.Ordinal));
    }

    /// <summary>去掉空白、标点与符号并转小写，避免「流浪地球」与「流浪 地球」判为不同。</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch)) builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }
}
