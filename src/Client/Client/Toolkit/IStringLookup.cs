using YPool.Client.Core.Text;

namespace YPool.Client.Toolkit;

/// <summary>The localised text for a <see cref="TextId"/> (see <c>ClientStrings</c>).</summary>
public interface IStringLookup
{
    string LookupString(TextId id);
}
