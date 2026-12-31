using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>A room: its open tables, and the results still to be told.</summary>
/// <param name="Tables">The open tables, by number.</param>
/// <param name="Openings">The number of the last opening of a table.</param>
/// <param name="Results">How many games have ended here.</param>
/// <param name="News">The results that somebody hasn't heard yet, by their place in that count.</param>
public readonly record struct RoomState(ImmutableDictionary<int, TableState> Tables, int Openings, long Results, ImmutableDictionary<long, Untold> News);
