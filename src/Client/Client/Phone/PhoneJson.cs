using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace YPool.Client.Phone;

/// <summary>How the page is told (made when the client is built: the browser's build leaves out what it can't see used).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PhoneState))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
[JsonSerializable(typeof(string[]))]
public sealed partial class PhoneJson : JsonSerializerContext;
