using System.Collections.Generic;
using System.Net.Http;
using YPool.Client.Room;

namespace YPool.Client.Tests;

/// <summary>A room applet that records the calls that would go to the server instead of sending them.</summary>
internal sealed class RecordingRoomApplet(IReadOnlyDictionary<string, string> parameters, HttpClient http) : RoomApplet(parameters, http)
{
    public List<string> Calls { get; } = [];

    /// <summary>The numbers of the tables that we may watch at.</summary>
    public HashSet<int> Watchable { get; } = [];

    /// <summary>There is no server, but its windows are used as if there were.</summary>
    public override bool IsConnected => true;

    public override bool MayWatch(RoomTable table) => Watchable.Contains(table.Number);

    public override void AcceptInvite(int table) => Calls.Add($"AcceptInvite {table}");

    public override void Ban(string name, int time, string reason) => Calls.Add($"Ban {name} {time} {reason}");

    public override void ChangeAvatar(int avatar) => Calls.Add($"ChangeAvatar {avatar}");

    public override void DeclineAllInvites(bool decline) => Calls.Add($"DeclineAllInvites {decline}");

    public override void DeclineInvite(int table, string reason) => Calls.Add($"DeclineInvite {table} {reason}");

    public override void Ignore(string name) => Calls.Add($"Ignore {name}");

    public override void JoinTable(int table) => Calls.Add($"JoinTable {table}");

    public override void Mute(string name, int time, string reason) => Calls.Add($"Mute {name} {time} {reason}");

    public override void NoIgnore(string name) => Calls.Add($"NoIgnore {name}");

    public override void Ping(string name) => Calls.Add($"Ping {name}");

    public override void PrivateChat(string name, string message) => Calls.Add($"PrivateChat {name} {message}");

    public override void Watch(string name) => Calls.Add($"Watch {name}");

    protected override void InstantMessagesFromFriendsOnly(bool on) => Calls.Add($"ImFromFriendsOnly {on}");
}
