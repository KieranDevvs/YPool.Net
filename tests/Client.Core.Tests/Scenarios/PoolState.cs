using System;
using System.Linq;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Core.Tests.Scenarios;

/// <summary>A game's whole state (every ball, its caches, the rules) as hex, in the legacy byte layout.</summary>
internal static class PoolState
{
    public static string Hex(PoolGame pool)
    {
        // A table joined a moment ago (its state hasn't arrived yet), or closed.
        if (pool.Rules is null || pool.Balls.Any(ball => ball is null))
        {
            return "(not loaded)";
        }

        var writer = new JavaDataWriter();
        pool.Write(writer);

        return Convert.ToHexStringLower(writer.WrittenSpan);
    }
}
