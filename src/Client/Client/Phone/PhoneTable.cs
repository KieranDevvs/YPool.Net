using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>A table.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Title">Its title.</param>
/// <param name="Seats">Its seats.</param>
/// <param name="Status">What the game waits for, or a hint.</param>
/// <param name="IsRunning">A game is on.</param>
/// <param name="IsPlaying">It is ours.</param>
/// <param name="IsMyTurn">It is our turn in it.</param>
/// <param name="MayAim">The cue is ours to aim: the power bar and the spin ball do something.</param>
/// <param name="Seconds">What is left of the time for this shot, in seconds, or null.</param>
/// <param name="SecondsPerShot">How long a shot may take, or 0.</param>
/// <param name="Start">The button that starts a game, while there is one to start.</param>
/// <param name="Reset">The button that racks the balls again, while it can be used.</param>
/// <param name="Menu">What else can be done at the table.</param>
/// <param name="Ways">The ways out of the game and of the table.</param>
/// <param name="Others">The others at the table, with us.</param>
/// <param name="Chat">What has been said here.</param>
public sealed record PhoneTable(
    int Number,
    string Title,
    IReadOnlyList<PhoneSeat> Seats,
    string Status,
    bool IsRunning,
    bool IsPlaying,
    bool IsMyTurn,
    bool MayAim,
    int? Seconds,
    int SecondsPerShot,
    PhoneItem? Start,
    PhoneItem? Reset,
    IReadOnlyList<PhoneItem> Menu,
    IReadOnlyList<PhoneItem> Ways,
    IReadOnlyList<PhonePlayer> Others,
    PhoneChat Chat);
