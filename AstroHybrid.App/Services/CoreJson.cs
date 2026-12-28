using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using AstroHybrid.App.Models;

namespace AstroHybrid.App.Services
{
    // Readers and writers for every type stored as JSON, generated at build time: the natively compiled launcher
    // has no reflection to build them with, and it starts faster without it.
    [JsonSerializable(typeof(AppSettings))]
    [JsonSerializable(typeof(GameFeatures))]
    [JsonSerializable(typeof(List<ControllerInfo>))]
    [JsonSerializable(typeof(List<GitHubRelease>))]
    [JsonSerializable(typeof(List<JsonElement>))]
    [JsonSerializable(typeof(Dictionary<string, string>))]
    internal sealed partial class CoreJson : JsonSerializerContext
    {
        public static readonly CoreJson Indented = new CoreJson(new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true });
        public static readonly CoreJson AnyCase = new CoreJson(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }
}
