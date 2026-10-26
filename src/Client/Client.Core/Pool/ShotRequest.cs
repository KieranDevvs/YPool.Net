using YPool.Common.Pool;

namespace YPool.Client.Core.Room;

/// <summary>A shot as the UI aims it (before the client applies the opening-break adjustments).</summary>
/// <param name="BallIndex">The ball struck (the cue ball, or any ball on a training table).</param>
/// <param name="CueTip">Where the cue was pulled back to (16.16); the distance from the ball is the power.</param>
/// <param name="EnglishOffset">Spin offset (Java <c>English.getPos</c>).</param>
/// <param name="FirstContact">Predicted first contact point (the aimer's ghost ball), or (0,0).</param>
/// <param name="HintBall">Predicted first ball hit, or -1.</param>
/// <param name="Power">The power the UI shows (0–120), used for the break jitter.</param>
public sealed record ShotRequest(int BallIndex, YIPoint CueTip, YIPoint EnglishOffset, YIPoint FirstContact, int HintBall, int Power);
