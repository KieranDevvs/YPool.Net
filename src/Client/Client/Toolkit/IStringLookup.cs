namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.StringLookuper</c>: the localised text for a string id (see <c>ClientStrings</c>).</summary>
public interface IStringLookup
{
    /// <summary>Java <c>lookupString</c>.</summary>
    string LookupString(int id);
}
