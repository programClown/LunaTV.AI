using LunaTV.AI.Models;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Services;

/// <summary>把一句自然语言翻译成「搜索意图」。AI 不可用时退回本地规则解析。</summary>
public interface IAIService
{
    Task<AiIntent> InterpretAsync(string text, AppConfig config, CancellationToken ct = default);

    /// <summary>连通性自检，返回一句人话结果。</summary>
    Task<string> PingAsync(AppConfig config, CancellationToken ct = default);
}

/// <summary>AI 解析结果。</summary>
/// <param name="Reply">给用户看的一句话（Luna 的回应）。</param>
/// <param name="Keyword">用于检索的关键词。</param>
/// <param name="Genre">类型过滤（可空）。</param>
/// <param name="AutoPlay">是否直接开始播放。</param>
/// <param name="UsedModel">true 表示走了真实模型，false 表示本地规则。</param>
public sealed record AiIntent(
    string Reply,
    string Keyword,
    string? Genre = null,
    bool AutoPlay = false,
    bool UsedModel = false);
