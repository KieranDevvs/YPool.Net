using YPool.Common.Pool;
namespace YPool.Client.Table;

/// <summary>
/// The table's collision sounds (Java <c>handleColl</c> and <c>playPoolSound</c>): the hits during one 15 ms tick are
/// counted, and at the end of the tick one sound is chosen for them, by priority: pocket, ball, cue, soft ball,
/// cushion.
/// </summary>
internal sealed class PoolSoundMixer
{
    public const string CueSound = "yog/resource/pool/cue.au";
    public const string BallSound = "yog/resource/pool/ball.au";
    public const string PocketSound = "yog/resource/pool/pocket.au";
    public const string CushionSound = "yog/resource/pool/cushion.au";
    public const string BallSoftSound = "yog/resource/pool/ball-soft.au";

    private bool _collided;                 // Java ypt_q
    private int _hardHits, _softHits, _cushionHits, _cueHits, _pocketed; // Java ypt_r, ypt_s, t, v, u

    /// <summary>
    /// Counts one collision. Other kinds count as a collision without a sound.
    /// </summary>
    public void Count(CollisionKind kind)
    {
        _collided = true;

        switch (kind)
        {
            case CollisionKind.Ball:
                _hardHits++;
                break;
            case CollisionKind.SoftBall:
                _softHits++;
                break;
            case CollisionKind.Cushion:
                _cushionHits++;
                break;
            case CollisionKind.Cue:
                _cueHits++;
                break;
            case CollisionKind.Pocket:
                _pocketed++;
                break;
        }
    }

    /// <summary>The end of a tick: the sound for its hits (null for none), and the counts start again.</summary>
    public string? EndTick()
    {
        var sound = _collided ? Choose() : null;
        _collided = false;
        _hardHits = _softHits = _cushionHits = _cueHits = _pocketed = 0;

        return sound;
    }

    private string? Choose()
    {
        if (_pocketed > 0)
        {
            return PocketSound;
        }

        if (_hardHits > 0)
        {
            return BallSound;
        }

        if (_cueHits > 0)
        {
            return CueSound;
        }

        if (_softHits > 0)
        {
            return BallSoftSound;
        }

        return _cushionHits > 0 ? CushionSound : null;
    }
}
