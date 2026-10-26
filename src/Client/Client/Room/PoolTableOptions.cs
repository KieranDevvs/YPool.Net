using System.Collections.Generic;
using YPool.Client.Toolkit;
using YPool.Common.Pool;

namespace YPool.Client.Room;

/// <summary><c>y.ycontrols.CustomTableOptions</c> + <c>y.po.PoolTableOptions</c>: what a pool table is.</summary>
public sealed class PoolTableOptions
{
    public string? GetOptions(IReadOnlyDictionary<string, string> properties, IStringLookup strings)
    {
        if (PoolGame.IsTraining(properties))
        {
            return null;
        }

        var options = new System.Text.StringBuilder();
        options.Append(PoolGame.IsNineBallGame(properties) ? strings.LookupString(0x665016b3) : strings.LookupString(0x665016b2));
        options.Append(' ');
        var timer = PoolGame.GetTimer(properties);
        options.Append(timer != -1 ? $"{timer}{strings.LookupString(0x6650132f)}" : strings.LookupString(0x6650132d));

        if (properties.ContainsKey("rd"))
        {
            options.Append(strings.LookupString(0x6650132e));
        }

        return options.ToString();
    }

    public int GetSitCount() => 2;

    /// <summary>Java <c>sa</c>: the caption over seat <paramref name="seat"/> in the table list's header (none for pool).</summary>
    public string GetSeatCaption(IStringLookup strings, int seat) => "";

    public string GetVersion() => "i";

    /// <summary>1 for practice tables (training or automat), 2 otherwise.</summary>
    public int IsTraining(IReadOnlyDictionary<string, string> properties) =>
        properties.ContainsKey("training") || properties.ContainsKey("automat") ? 1 : 2;

    /// <summary>Java <c>CustomTableOptions.toString</c>: the options plus the table's description.</summary>
    public string? ToString(IReadOnlyDictionary<string, string> properties, IStringLookup strings)
    {
        var text = GetOptions(properties, strings);

        if (properties.TryGetValue("dc", out var description))
        {
            text = $"{(text is null ? "" : $"{text} ")}{description}";
        }

        return text;
    }

    /// <summary>Java <c>createTableCreator</c>.</summary>
    public PoolTableCreator CreateTableCreator() => new();
}
