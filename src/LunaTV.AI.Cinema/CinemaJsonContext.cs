using System.Text.Json.Serialization;
using LunaTV.AI.Cinema.Models;
using LunaTV.AI.Cinema.Services;

namespace LunaTV.AI.Cinema;

/// <summary>
/// AOT 友好的 JSON 元数据登记表：sources.json 的快照与源列表在这里生成 converter。
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CinemaSourceStore.Snapshot))]
[JsonSerializable(typeof(CinemaSource))]
[JsonSerializable(typeof(List<CinemaSource>))]
internal sealed partial class CinemaJsonContext : JsonSerializerContext
{
}
