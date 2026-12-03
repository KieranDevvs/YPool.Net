using System;
using YPool.Client.Core.Transport;

namespace YPool.Client.Core.Room;

/// <summary>Client settings that the original applet took from its page parameters.</summary>
public sealed class ClientOptions
{
    /// <summary>Language code sent at login and used to pick the string table.</summary>
    public string InternationalCode { get; set; } = "us";

    /// <summary>
    /// The agent string sent at login (the original applet's <c>agent</c> page parameter, "undefined" by default). A
    /// server configured with <c>RequiredClientHash</c> expects <c>|rph-client-hash=&lt;sha256&gt;</c> appended.
    /// </summary>
    public string ReportedAgent { get; set; } = "undefined";


    /// <summary>
    /// How often the shooter's cue and spin are sent to watchers (the original applet's <c>update</c> page parameter,
    /// seconds).
    /// </summary>
    public int AimUpdateSeconds { get; init; } = 1;


    /// <summary>The localised strings for messages the client composes itself (null = built-in English).</summary>
    public Text.ClientStrings? Strings { get; set; }

    /// <summary>Random numbers for the opening-break power jitter.</summary>
    public Func<int, int> NextRandom { get; init; } = Random.Shared.Next;

    /// <summary>How the client reaches the game server: TCP (the desktop), or a WebSocket (the browser).</summary>
    public ITransportFactory Transports { get; set; } = new TcpTransportFactory();

    /// <summary>Records every shot at every table (null: no recording). Kept across reconnections.</summary>
    public ShotRecorder? ShotRecorder { get; set; }
}
