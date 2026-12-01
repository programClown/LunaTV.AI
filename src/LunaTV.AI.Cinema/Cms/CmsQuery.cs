namespace LunaTV.AI.Cinema.Cms;

/// <summary>苹果 CMS 的请求地址拼装，与 LibreTV 的 <c>cms-parser</c> 保持一致。</summary>
public static class CmsQuery
{
    /// <summary><c>?ac=videolist&amp;wd=关键词&amp;pg=n</c></summary>
    public static string Search(string apiUrl, string keyword, int page = 1) =>
        Append(apiUrl, $"ac=videolist&wd={Uri.EscapeDataString(keyword)}&pg={page}");

    /// <summary><c>?ac=videolist&amp;ids=影片ID</c></summary>
    public static string Detail(string apiUrl, string vodId) =>
        Append(apiUrl, $"ac=videolist&ids={Uri.EscapeDataString(vodId)}");

    /// <summary>接口地址本身可能已带查询串（部分源把参数写在地址里）。</summary>
    private static string Append(string apiUrl, string query) =>
        apiUrl.IndexOf('?', StringComparison.Ordinal) >= 0 ? $"{apiUrl}&{query}" : $"{apiUrl}?{query}";
}
