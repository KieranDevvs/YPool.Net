using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Protocol.Messages;

namespace YPool.Client.Core.Tests.Scenarios;

/// <summary>Table commands the scenarios send directly: the client only offers them when the rules ask for them.</summary>
internal static class ScenarioCommands
{
    public static void SelectGroup(RoomClient room, int table, BallGroup group) => room.Send(new ClientMessage.SelectGroup(table, (int)group));

    public static void CallPocket(RoomClient room, int table, int pocket) => room.Send(new ClientMessage.CallPocket(table, pocket));
}
