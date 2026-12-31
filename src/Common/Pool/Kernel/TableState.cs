using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// A table and the game on it: all that the rules around a game go by, and all that they change. Players are numbers above 0.
/// Two players are never one number, and one player is one number for as long as the table is open.
/// </summary>
/// <param name="Opening">Which opening of a table this is: a table that closes and opens again has another number.</param>
/// <param name="Settings">What it was opened with.</param>
/// <param name="Now">The time up to which everything has been worked out, in milliseconds.</param>
/// <param name="Privacy">Who may watch and sit.</param>
/// <param name="Host">Who may invite, boot and change the privacy.</param>
/// <param name="There">Who is at the table, in the order they came.</param>
/// <param name="Invited">Who counts as invited.</param>
/// <param name="Barred">Who was booted, until they are invited again.</param>
/// <param name="Told">Those of them who know it.</param>
/// <param name="Unaware">Those of them who counted as invited and, not having been there, still think they do.</param>
/// <param name="Invitations">The invitations nobody has answered yet: who has one, and from whom.</param>
/// <param name="Seat0">The first seat.</param>
/// <param name="Seat1">The second seat; nobody sits there in training.</param>
/// <param name="Game">The game by its own rules: the one that is running, or the last one.</param>
/// <param name="GameNumber">The number of the game that is running, or of the last one.</param>
/// <param name="Turn">The number of the turn: another one for each shot and each choice of a group.</param>
/// <param name="Since">When what the game is waiting for began: the start, the shot, the choice.</param>
/// <param name="Empty">When the last of the two seats emptied, if both are empty.</param>
/// <param name="First">The seat with the first shot, in this game or the last one.</param>
/// <param name="Struck">A shot has been struck, in this game or the last one.</param>
/// <param name="Last0">Who last sat in seat 0 before the last game ended, or nobody.</param>
/// <param name="Last1">The same for seat 1.</param>
/// <param name="SameStart">The game starts as the last one did: the same rack, and the same draw for the break.</param>
/// <param name="Requests">The number of the last request to cancel.</param>
public readonly record struct TableState(
    int Opening,
    TableSettings Settings,
    long Now,
    TablePrivacy Privacy,
    int Host,
    ImmutableArray<int> There,
    ImmutableHashSet<int> Invited,
    ImmutableHashSet<int> Barred,
    ImmutableHashSet<int> Told,
    ImmutableHashSet<int> Unaware,
    ImmutableDictionary<int, ImmutableHashSet<int>> Invitations,
    Seat Seat0,
    Seat Seat1,
    RulesState Game,
    int GameNumber,
    int Turn,
    long Since,
    long Empty,
    int First,
    bool Struck,
    int Last0,
    int Last1,
    bool SameStart,
    int Requests);
