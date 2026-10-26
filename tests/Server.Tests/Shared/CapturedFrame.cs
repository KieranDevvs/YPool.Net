using YPool.Common.Protocol;

namespace YPool.Server.Tests;

/// <summary>A decoded frame of a <c>.ycap</c> recording, with the capture time (ms) of the chunk that completed it.</summary>
internal sealed record CapturedFrame(int Connection, FrameDirection Direction, long TimeMilliseconds, int Sequence, YahooFrame Frame);
