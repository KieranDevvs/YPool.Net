using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>The controls of the player at a screen, and all that their screen shows of them.</summary>
/// <param name="Stage">What the controls are waiting for.</param>
/// <param name="Shot">The number of the shot that is theirs to make, or 0.</param>
/// <param name="Ball">The ball the cue is on, or -1 if there is none to strike.</param>
/// <param name="Place">Where that ball is.</param>
/// <param name="Cue">From the cue's tip to its butt: 150 px. The shot goes the other way.</param>
/// <param name="Pull">How far it is pulled back, from 0 to 120 px.</param>
/// <param name="Pulled">A hand or a key has pulled it, so letting go, or the space bar, shoots.</param>
/// <param name="Mark">Where the spin mark is, from the centre, in half pixels.</param>
/// <param name="Carried">The ball that is in a hand, or -1. While there is one the cue is hidden.</param>
/// <param name="CarriedAt">Where that ball is shown.</param>
/// <param name="OnAim">Who has hold of the cue to aim it.</param>
/// <param name="OnPull">Who has hold of it to pull it.</param>
/// <param name="OnMark">Who has hold of the spin mark.</param>
/// <param name="OnBall">Who has hold of a ball.</param>
/// <param name="OnTouch">A finger that hasn't taken hold of anything yet.</param>
/// <param name="Down">The keys that are down.</param>
/// <param name="Stale">Those that were down before this shot: they do nothing until they are let go.</param>
/// <param name="Turning">Which way an arrow key turns the cue: 1, -1 or 0.</param>
/// <param name="Fast">It turns it fast.</param>
/// <param name="Since">When that key went down, in milliseconds.</param>
/// <param name="Told">What the other screens were last told.</param>
public readonly record struct ControlState(
    ControlStage Stage,
    int Shot,
    int Ball,
    Vec Place,
    Vec Cue,
    int Pull,
    bool Pulled,
    Vec Mark,
    int Carried,
    Vec CarriedAt,
    Hold OnAim,
    Hold OnPull,
    Hold OnMark,
    Hold OnBall,
    Hold OnTouch,
    ImmutableHashSet<int> Down,
    ImmutableHashSet<int> Stale,
    int Turning,
    bool Fast,
    long Since,
    CueView Told);
