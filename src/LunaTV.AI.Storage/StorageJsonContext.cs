using System.Text.Json.Serialization;
using LunaTV.AI.Storage.Models;

namespace LunaTV.AI.Storage;

/// <summary>
/// AOT 友好的 JSON 元数据登记表：config.json 与旧版 history.json 用到的类型都在这里
/// 由源生成器产出 converter，运行时不再需要反射构造 <c>JsonConverter</c>。
/// <para>
/// 只加类型、不改字段名；<see cref="JsonSerializerOptions"/> 的缩进与大小写策略
/// 仍在调用方声明，这里只负责元数据。
/// </para>
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(HistoryItem))]
[JsonSerializable(typeof(List<HistoryItem>))]
internal sealed partial class StorageJsonContext : JsonSerializerContext
{
}
