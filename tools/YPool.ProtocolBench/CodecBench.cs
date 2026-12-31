using System;
using System.Diagnostics;
using System.Globalization;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Rooms;

namespace YPool.ProtocolBench;

/// <summary>Nanoseconds per message for the hot paths of the codec: decoding a client's aim update, building the relay.</summary>
internal static class CodecBench
{
    public static void Run(int iterations)
    {
        var view = new CueView(77, 0, new Vec(-(150 << 16), 5 << 16), 30 << 16, new Vec(3, -4));
        var cue = new ClientMessage.Cue(3, view).ToArray();
        var chat = new ClientMessage.TableChat(3, "round 120 at table 47").ToArray();
        long checksum = 0;

        Time("decode cue", iterations, () => checksum += ((ClientMessage.Cue)ClientMessage.Read(cue)).View.Pull);
        Time("decode chat", iterations, () => checksum += ((ClientMessage.TableChat)ClientMessage.Read(chat)).Text.Length);
        Time("build cue relay", iterations, () =>
        {
            using var message = ServerMessage.Create(ServerMessageId.Cue, 3);
            TableWire.WriteCue(message.Writer, view);
            checksum += message.Span.Length;
        });
        Time("build chat relay", iterations, () =>
        {
            using var message = ServerMessage.Create(ServerMessageId.TableChat, 3).Text("p0042").Text("round 120 at table 47");
            checksum += message.Span.Length;
        });
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"(checksum {checksum})"));
    }

    private static void Time(string what, int iterations, Action action)
    {
        for (var i = 0; i < iterations / 10; i++)
        {
            action();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();

        for (var i = 0; i < iterations; i++)
        {
            action();
        }

        var elapsed = Stopwatch.GetElapsedTime(start);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"| {what} | {elapsed.TotalNanoseconds / iterations:F1} ns | {(GC.GetAllocatedBytesForCurrentThread() - allocated) / (double)iterations:F0} B |"));
    }
}
