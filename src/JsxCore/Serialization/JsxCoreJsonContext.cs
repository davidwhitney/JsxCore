using System.Text.Json;
using System.Text.Json.Serialization;
using JsxCore.Compilation.Assets;
using JsxCore.Rendering;

namespace JsxCore.Serialization;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    WriteIndented = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ViewManifest))]
[JsonSerializable(typeof(ViewModule))]
internal sealed partial class ViewManifestJsonContext : JsonSerializerContext;

internal sealed record ImportMapPayload(IReadOnlyDictionary<string, string> Imports);

internal sealed record MountViewConfig(string ContainerId, string ModelId, bool Hydrate);

internal sealed record HotReloadConfig(string? Endpoint, string Entry);

internal sealed record HotReloadUpdatePayload(string Type, string Version);

internal sealed record HotReloadErrorPayload(string Type, string Title, string Detail);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(HeadDescriptor))]
[JsonSerializable(typeof(ServerRenderResult))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, object?>))]
[JsonSerializable(typeof(ImportMapPayload))]
[JsonSerializable(typeof(MountViewConfig))]
[JsonSerializable(typeof(HotReloadConfig))]
[JsonSerializable(typeof(HotReloadUpdatePayload))]
[JsonSerializable(typeof(HotReloadErrorPayload))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(sbyte))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(ushort))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(ulong))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(Guid))]
[JsonSerializable(typeof(DateTime))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(DateOnly))]
[JsonSerializable(typeof(TimeOnly))]
[JsonSerializable(typeof(TimeSpan))]
[JsonSerializable(typeof(Uri))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
internal sealed partial class ServerRenderJsonContext : JsonSerializerContext;
