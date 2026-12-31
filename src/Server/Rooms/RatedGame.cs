using System;
using YPool.Common.Pool.Kernel;

namespace YPool.Server.Rooms;

/// <summary>A rated game that is over.</summary>
/// <param name="Kind">Which rules it went by.</param>
/// <param name="Started">When it began.</param>
/// <param name="Player0">Who had the first seat.</param>
/// <param name="Player1">Who had the second.</param>
/// <param name="Winner">The seat that won.</param>
public sealed record RatedGame(GameKind Kind, DateTimeOffset Started, string Player0, string Player1, int Winner);
