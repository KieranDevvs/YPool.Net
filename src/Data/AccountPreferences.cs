using System;
using System.Collections.Generic;
using System.Globalization;

namespace YPool.Data;

/// <summary>
/// The client preferences the server stores per account (legacy <c>ids</c> columns, addressed by key in the
/// protocol). The original wrote whatever column name the client sent; the port only accepts these keys.
/// </summary>
public static class AccountPreferences
{
    private sealed record Preference(Func<Account, string> Get, Func<Account, string, bool> Set);

    private static readonly Dictionary<string, Preference> Map = new(StringComparer.Ordinal)
    {
        ["games_common_sound"] = Int(account => account.GamesCommonSound, (account, value) => account.GamesCommonSound = value),
        ["prowler_g"] = Int(account => account.ProwlerG, (account, value) => account.ProwlerG = value),
        ["games_common_profanity"] = Int(account => account.GamesCommonProfanity, (account, value) => account.GamesCommonProfanity = value),
        ["games_common_hidestar"] = Int(account => account.GamesCommonHidestar, (account, value) => account.GamesCommonHidestar = value),
        ["games_common_smallwindows"] = Int(account => account.GamesCommonSmallwindows, (account, value) => account.GamesCommonSmallwindows = value),
        ["games_common_automove"] = Int(account => account.GamesCommonAutomove, (account, value) => account.GamesCommonAutomove = value),
        ["pool_table_color"] = new(account => account.PoolTableColor, (account, value) =>
        {
            if (value.Length > 16)
            {
                return false;
            }

            account.PoolTableColor = value;

            return true;
        }),
        ["pool_cue_tap"] = Int(account => account.PoolCueTap, (account, value) => account.PoolCueTap = value),
        ["pool_cue_max"] = Int(account => account.PoolCueMax, (account, value) => account.PoolCueMax = value),
        ["pool_cue_delay"] = Int(account => account.PoolCueDelay, (account, value) => account.PoolCueDelay = value),
        ["pool_cue_ramp"] = Int(account => account.PoolCueRamp, (account, value) => account.PoolCueRamp = value),
    };

    /// <summary>The keys sent to a client entering a pool room, in the legacy order.</summary>
    public static readonly IReadOnlyList<string> PoolRoomKeys =
    [
        "games_common_sound", "prowler_g", "games_common_profanity", "games_common_hidestar",
        "games_common_smallwindows", "games_common_automove", "pool_table_color", "pool_cue_tap",
        "pool_cue_max", "pool_cue_delay", "pool_cue_ramp",
    ];

    public static bool IsKnown(string key) => Map.ContainsKey(key);

    public static string Get(Account account, string key) => Map[key].Get(account);

    /// <summary>Sets a preference; false if the key is unknown or the value doesn't fit the column.</summary>
    public static bool TrySet(Account account, string key, string value) =>
        Map.TryGetValue(key, out var preference) && preference.Set(account, value);

    private static Preference Int(Func<Account, int> get, Action<Account, int> set) =>
        new(account => get(account).ToString(CultureInfo.InvariantCulture), (account, text) =>
        {
            if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            {
                return false;
            }

            set(account, number);

            return true;
        });
}
