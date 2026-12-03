using System.Text.Json.Serialization;

namespace YPool.Client.Desktop;

/// <summary>The settings file's JSON, generated at compile time: indented, property names as declared.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(DesktopSettings))]
internal sealed partial class DesktopSettingsJson : JsonSerializerContext
{
}
