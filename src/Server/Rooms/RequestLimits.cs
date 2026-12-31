namespace YPool.Server.Rooms;

/// <summary>
/// What one player has asked for lately, of every kind that has a limit: in all the rooms they are in, and also if they have just been away
/// (<see cref="Lobby.ReleaseProfile"/>), so that nobody gets round a limit by coming in again. Game-loop only.
/// </summary>
/// <remarks>The original's limits: chat 60 in 3 s, bursts 150 in 2 s, id properties 300 in 3 s.</remarks>
internal sealed class RequestLimits
{
    /// <summary>As long as the longest of them looks back, in milliseconds.</summary>
    public const long Memory = 60_000;

    public FloodRecord Chat { get; } = FloodRecord.Chat();
    public FloodRecord PrivateChat { get; } = FloodRecord.Chat();
    public FloodRecord Ping { get; } = FloodRecord.Burst();
    public FloodRecord Pong { get; } = FloodRecord.Burst();
    public FloodRecord JoinTable { get; } = FloodRecord.Chat();
    public FloodRecord Sit { get; } = FloodRecord.Burst();
    public FloodRecord ChangeTablePrivacy { get; } = FloodRecord.Burst();
    public FloodRecord DeclineInvite { get; } = FloodRecord.Burst();
    public FloodRecord Invite { get; } = FloodRecord.Burst();
    public FloodRecord SetAvatar { get; } = FloodRecord.Burst();
    public FloodRecord ChangeIdProperty { get; } = FloodRecord.IdProperty();
    public FloodRecord CancelRequest { get; } = FloodRecord.Burst();
    public FloodRecord CancelResponse { get; } = FloodRecord.Burst();
    public FloodRecord TableChat { get; } = FloodRecord.Chat();
    public FloodRecord Focus { get; } = FloodRecord.Burst();
    public FloodRecord Start { get; } = FloodRecord.Burst();
    public FloodRecord Information { get; } = FloodRecord.Chat();
    public FloodRecord Cue { get; } = FloodRecord.Burst();

    /// <summary>Whatever has no limit of its own.</summary>
    public FloodRecord Request { get; } = FloodRecord.Burst();

    public FloodRecord ErrorReports { get; } = FloodRecord.ErrorReports();
}
