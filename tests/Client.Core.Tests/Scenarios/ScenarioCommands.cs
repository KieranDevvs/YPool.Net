using YPool.Client.Core.Room;
using YPool.Common.Pool;

namespace YPool.Client.Core.Tests.Scenarios;

/// <summary>Table commands the scenarios send directly: the client only offers them when the rules ask for them.</summary>
internal static class ScenarioCommands
{
    public static void SelectGroup(RoomClient room, int table, BallGroup group) => room.Send(table, message => message.Byte(0x95).Int((int)group));

    public static void CallPocket(RoomClient room, int table, int pocket) => room.Send(table, message => message.Byte(0x8E).Int(pocket));
}
