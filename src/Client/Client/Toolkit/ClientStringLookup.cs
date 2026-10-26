namespace YPool.Client.Toolkit;

/// <summary>Adapts the client's dictionaries to the toolkit.</summary>
public sealed class ClientStringLookup(YPool.Client.Core.Text.ClientStrings strings) : IStringLookup
{
    public string LookupString(int id) => strings[id];
}
