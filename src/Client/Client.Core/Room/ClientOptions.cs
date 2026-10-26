using System;
using YPool.Client.Core.Transport;

namespace YPool.Client.Core.Room;

/// <summary>Client settings that the Java applet took from its page parameters.</summary>
public sealed class ClientOptions
{
    /// <summary>Language code sent at login and used to pick the string table (Java <c>intl_code</c>).</summary>
    public string InternationalCode { get; set; } = "us";

    /// <summary>
    /// The agent string sent at login (Java <c>agent</c> parameter, "undefined" by default). A server configured
    /// with <c>RequiredClientHash</c> expects <c>|rph-client-hash=&lt;sha256&gt;</c> appended.
    /// </summary>
    public string ReportedAgent { get; set; } = "undefined";

    /// <summary>
    /// If set, sent once after the welcome message as <c>~RESOLUTION &lt;value&gt;</c> (Java reported
    /// <c>java.awt.Dimension[width=…,height=…]</c>). Null sends nothing.
    /// </summary>
    public string? ScreenSizeStatus { get; set; }

    /// <summary>How often the shooter's cue and spin are sent to watchers (Java <c>update</c> parameter, seconds).</summary>
    public int AimUpdateSeconds { get; init; } = 1;

    /// <summary>The numeric self-test text sent when joining a table (<c>0x9F</c>); the servers ignore it.</summary>
    public string? PrecisionReport { get; init; }

    /// <summary>The localised strings for messages the client composes itself (null = built-in English).</summary>
    public Text.ClientStrings? Strings { get; set; }

    /// <summary>Random numbers for the opening-break power jitter (Java <c>new Random()</c>).</summary>
    public Func<int, int> NextRandom { get; init; } = Random.Shared.Next;

    /// <summary>How the client reaches the game server: TCP (the desktop), or a WebSocket (the browser).</summary>
    public ITransportFactory Transports { get; set; } = new TcpTransportFactory();

    /// <summary>Records every shot at every table (null: no recording). Kept across reconnections.</summary>
    public ShotRecorder? ShotRecorder { get; set; }
}
