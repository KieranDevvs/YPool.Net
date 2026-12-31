using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;

namespace YPool.Client.Core.Room;

/// <summary>What the server told of a table we're at.</summary>
/// <param name="State">The table as it is now, by the rules, as far as we may know it.</param>
/// <param name="Balls">What happened to the balls.</param>
/// <param name="Struck">The ball that was struck, if one was.</param>
/// <param name="Aim">How.</param>
/// <param name="Table">The balls, if they were sent.</param>
/// <param name="Rail">The potted ones.</param>
/// <param name="IsRolling">They were sent in the middle of a shot, which goes on.</param>
internal sealed record TableNews(TableState State, BallsNews Balls, int Struck, Aim Aim, TableBalls Table, RailState Rail, bool IsRolling);
