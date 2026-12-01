namespace LunaTV.AI.Cinema.Cms;

/// <summary>
/// 成人内容识别。这里只做「分类判定」——命中关键词的类型名会被标记为成人，
/// 由上层决定是否隐藏；不涉及任何内容获取。
/// </summary>
public static class AdultContent
{
    private static readonly string[] TypeKeywords =
    [
        "伦理", "福利", "里番", "无码", "有码", "无码流出", "中文字幕无码",
        "成人", "18禁", "三级", "情色", "艳情", "自拍", "偷拍", "门事件",
        "国产传媒", "传媒团队", "SWAG", "麻豆", "果冻", "蜜桃", "精东",
        "主播", "擦边", "写真", "福利姬", "探花", "黑料"
    ];

    /// <summary>类型名（<c>type_name</c>）是否属于成人分类。</summary>
    public static bool IsAdultType(string? typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName)) return false;
        var t = typeName.Trim();
        var lower = t.ToLowerInvariant();
        return TypeKeywords.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase)
                                     || lower.Contains(k, StringComparison.Ordinal));
    }

    /// <summary>源名称自带分级标记（订阅清单里通常用 🔞 前缀）。</summary>
    public static bool IsAdultSourceName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("🔞", StringComparison.Ordinal)
               || name.Contains("成人", StringComparison.Ordinal)
               || name.Contains("18禁", StringComparison.OrdinalIgnoreCase);
    }
}
