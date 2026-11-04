using System.Collections.Generic;
using YPool.Client.Core.Text;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Room;

/// <summary>What the room needs to know about pool tables: seats, options text, version and table creator.</summary>
public sealed class PoolTableOptions
{
    public string? GetOptions(IReadOnlyDictionary<string, string> properties, IStringLookup strings)
    {
        if (PoolGame.IsTraining(properties))
        {
            return null;
        }

        var options = new System.Text.StringBuilder();
        options.Append(PoolGame.IsNineBallGame(properties) ? strings.LookupString(TextId.NineBallOption) : strings.LookupString(TextId.EightBallOption));
        options.Append(' ');
        var timer = PoolGame.GetTimer(properties);
        options.Append(timer != -1 ? $"{timer}{strings.LookupString(TextId.SecondsPerMove)}" : strings.LookupString(TextId.NoTimer));

        if (properties.ContainsKey("rd"))
        {
            options.Append(strings.LookupString(TextId.Rated));
        }

        return options.ToString();
    }

    public int SitCount => 2;

    /// <summary>The caption over seat <paramref name="seat"/> in the table list's header (none for pool).</summary>
    public string GetSeatCaption(IStringLookup strings, int seat) => "";

    public string Version => "i";

    /// <summary>1 for practice tables (training or automat), 2 otherwise.</summary>
    public int IsTraining(IReadOnlyDictionary<string, string> properties) =>
        properties.ContainsKey("training") || properties.ContainsKey("automat") ? 1 : 2;

    /// <summary>The options plus the table's description.</summary>
    public string? ToString(IReadOnlyDictionary<string, string> properties, IStringLookup strings)
    {
        var text = GetOptions(properties, strings);

        if (properties.TryGetValue("dc", out var description))
        {
            text = $"{(text is null ? "" : $"{text} ")}{description}";
        }

        return text;
    }

    public PoolTableCreator CreateTableCreator() => new();
}
