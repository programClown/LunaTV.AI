using System.Text.Json.Serialization;

namespace LunaTV.AI.Services;

/// <summary>Chat Completions 的一条消息。</summary>
internal sealed record ChatMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

/// <summary>Chat Completions 请求体，字段名与 OpenAI 接口保持一致。</summary>
internal sealed record ChatCompletionRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("max_tokens")] int MaxTokens,
    [property: JsonPropertyName("messages")] ChatMessage[] Messages);

/// <summary>
/// AOT 友好的 JSON 元数据：请求体在编译期生成 converter。
/// 原先用匿名类型序列化，Native AOT 下没有对应元数据会直接抛出 NotSupportedException。
/// </summary>
[JsonSerializable(typeof(ChatCompletionRequest))]
[JsonSerializable(typeof(ChatMessage))]
internal sealed partial class AiJsonContext : JsonSerializerContext
{
}
