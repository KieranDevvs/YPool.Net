namespace YPool.Client.Room;

/// <summary>
/// What the table list sends with its action event (Java: a <c>Vector{table, Integer seat}</c>): the table, and the
/// seat to sit in (-1: watch).
/// </summary>
public sealed record TableListAction(RoomTable Table, int Seat);
