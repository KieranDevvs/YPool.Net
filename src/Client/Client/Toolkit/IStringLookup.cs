namespace YPool.Client.Toolkit;

/// <summary>The localised text for a string id (see <c>ClientStrings</c>).</summary>
public interface IStringLookup
{
    string LookupString(int id);
}
