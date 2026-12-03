using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Core.Room;

/// <summary>
/// Reads and writes recorded shots as a JSON file (<c>"format": "ypool-shots"</c>). Each shot has a readable part,
/// with the shot in plain units, both outcomes and where they differ, and what a replay found, plus the exact
/// state before the shot (<c>stateBefore</c>, every non-zero value by name), from which the shot can be restored
/// and replayed bit for bit. Positions are pixels on the table; the raw 16.16 fixed-point values are kept as well.
/// </summary>
public static class ShotCaptureFile
{
    public const string Format = "ypool-shots";

    public const int Version = 1;

    /// <summary>A file name for an export made now.</summary>
    public static string SuggestedName(DateTime now, long? shot = null) => shot is { } shotNumber
        ? string.Create(CultureInfo.InvariantCulture, $"ypool-shot-{shotNumber}-{now:yyyyMMdd-HHmmss}.json")
        : string.Create(CultureInfo.InvariantCulture, $"ypool-shots-{now:yyyyMMdd-HHmmss}.json");

    /// <summary>
    /// Writes <paramref name="captures"/>. Each shot is replayed from its saved state to report what the replay found;
    /// with <paramref name="includeFrames"/>, every ball's position on every engine step is included too.
    /// </summary>
    public static byte[] Write(IReadOnlyList<ShotCapture> captures, bool includeFrames, DateTime nowUtc) =>
        WriteAsync(captures, includeFrames, nowUtc, yieldEvery: 0).GetAwaiter().GetResult();

    /// <summary>
    /// <see cref="Write"/>, letting the caller's thread get on with other work every <paramref name="yieldEvery"/>
    /// shots (a shot takes about 10 ms, mostly its replay), and reporting how many are done.
    /// </summary>
    public static async Task<byte[]> WriteAsync(IReadOnlyList<ShotCapture> captures, bool includeFrames, DateTime nowUtc,
        int yieldEvery = 10, Action<int>? progress = null)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", Format);
            writer.WriteNumber("version", Version);
            writer.WriteString("exportedUtc", nowUtc.ToString("o", CultureInfo.InvariantCulture));
            writer.WriteString("about",
                "YPool shot recorder export. Positions are table pixels (x across, y down); raw values are 16.16 fixed point "
                + "(65536 = 1 px). 'local' is this client's own simulation, 'server' the server's authoritative result, "
                + "'replay' the shot played again from 'stateBefore', the exact state before the strike (values not "
                + "listed are zero). Suspicious events are balls moved without their velocity carrying them there.");

            writer.WriteNumber("count", captures.Count);
            writer.WriteStartArray("shots");

            for (var i = 0; i < captures.Count; i++)
            {
                WriteShot(writer, captures[i], includeFrames);

                if (yieldEvery > 0 && (i + 1) % yieldEvery == 0 && i + 1 < captures.Count)
                {
                    progress?.Invoke(i + 1);
                    await Task.Yield();
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteShot(Utf8JsonWriter writer, ShotCapture capture, bool includeFrames)
    {
        var before = capture.RestoreBefore();
        var ball = before.GetBall(capture.Strike.Index);
        var replay = capture.Replay(recordFrames: includeFrames);

        writer.WriteStartObject();
        writer.WriteNumber("number", capture.Number);
        writer.WriteString("timeUtc", capture.TimeUtc.ToString("o", CultureInfo.InvariantCulture));
        writer.WriteNumber("table", capture.Table);
        writer.WriteString("game", capture.GameType);
        writer.WriteNumber("seats", capture.Seats);
        writer.WriteStartObject("properties");

        foreach (var pair in capture.Properties.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            writer.WriteString(pair.Key, pair.Value);
        }

        writer.WriteEndObject();

        if (capture.Shooter is null)
        {
            writer.WriteNull("shooter");
        }
        else
        {
            writer.WriteString("shooter", capture.Shooter);
        }

        writer.WriteBoolean("mine", capture.Mine);
        writer.WriteBoolean("smoothMotion", capture.SmoothMotion);

        writer.WriteStartObject("strike");
        writer.WriteNumber("turn", capture.Strike.Turn);
        writer.WriteNumber("ball", capture.Strike.Index);
        writer.WriteNumber("angleDegrees", Math.Round(capture.Strike.AngleDegrees(ball), 4));
        writer.WriteNumber("power", Math.Round(capture.Strike.Power(ball), 4));
        Point(writer, "cueTip", capture.Strike.CueTip);
        Point(writer, "english", capture.Strike.EnglishOffset);
        Point(writer, "firstContactHint", capture.Strike.FirstContact);
        writer.WriteNumber("hintBall", capture.Strike.HintBall);
        writer.WriteEndObject();

        if (capture.Requested is { } request)
        {
            writer.WriteStartObject("requested");
            writer.WriteString("note", "the shot as aimed, before the client's break adjustments; power is the cue pull");
            writer.WriteNumber("power", request.Power);
            Point(writer, "cueTip", request.CueTip);
            Point(writer, "english", request.EnglishOffset);
            Point(writer, "firstContactHint", request.FirstContact);
            writer.WriteNumber("hintBall", request.HintBall);
            writer.WriteEndObject();
        }

        writer.WriteString("rulesBefore", capture.RulesBefore);
        writer.WriteStartArray("ballsBefore");

        foreach (var startBall in before.Balls)
        {
            writer.WriteStringValue(new BallPosition(startBall.Index, startBall.X, startBall.Y, startBall.PocketIndex).ToString());
        }

        writer.WriteEndArray();

        writer.WriteBoolean("interrupted", capture.Interrupted);
        writer.WriteBoolean("serverBeforeLocalStop", capture.ServerBeforeLocalStop);

        if (capture.LocalTicks is { } localTicks)
        {
            writer.WriteNumber("localTicks", localTicks);
        }

        Outcome(writer, "local", capture.Local);
        Outcome(writer, "server", capture.Server);
        Lines(writer, "serverDifferences", capture.ServerDifferences);
        Lines(writer, "movedSinceLastResult", capture.MovedSinceLastResult);

        if (capture.RulesAfter is not null)
        {
            writer.WriteString("rulesAfter", capture.RulesAfter);
        }

        writer.WriteStartObject("replay");
        writer.WriteBoolean("accepted", replay.Accepted);
        writer.WriteBoolean("stopped", replay.Stopped);
        writer.WriteNumber("ticks", replay.Ticks);

        if (replay.Rules is not null)
        {
            writer.WriteString("rules", replay.Rules);
        }

        if (replay.Outcome is not null && capture.Local is not null)
        {
            Lines(writer, "differencesFromLocal", replay.Outcome.Differences(capture.Local));
        }

        if (replay.Outcome is not null && capture.Server is not null)
        {
            Lines(writer, "differencesFromServer", replay.Outcome.Differences(capture.Server));
        }

        Outcome(writer, "outcome", replay.Outcome);
        Lines(writer, "suspicious", replay.Suspicious.Select(suspiciousEvent => suspiciousEvent.ToString()).ToList());
        Lines(writer, "events", replay.Events.Select(replayEvent => replayEvent.ToString()).ToList());

        if (includeFrames)
        {
            writer.WriteString("framesNote", "one row per engine step (row 0 = before the strike): x, y, pocket for each ball in turn");
            writer.WriteStartArray("frames");

            foreach (var frame in replay.Frames)
            {
                writer.WriteStartArray();

                for (var i = 0; i < frame.Length; i += 3)
                {
                    writer.WriteNumberValue(Math.Round(Fixed.FromRaw(frame[i]).ToDouble(), 4));
                    writer.WriteNumberValue(Math.Round(Fixed.FromRaw(frame[i + 1]).ToDouble(), 4));
                    writer.WriteNumberValue(frame[i + 2]);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();

        writer.WriteStartObject("stateBefore");

        foreach (var stateValue in PoolSnapshot.Describe(before))
        {
            if (stateValue.Value != 0)
            {
                writer.WriteNumber(stateValue.Key, stateValue.Value);
            }
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void Point(Utf8JsonWriter writer, string name, YIPoint point)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("x", Math.Round(point.X.ToDouble(), 4));
        writer.WriteNumber("y", Math.Round(point.Y.ToDouble(), 4));
        writer.WriteNumber("rawX", point.X.Raw);
        writer.WriteNumber("rawY", point.Y.Raw);
        writer.WriteEndObject();
    }

    private static void Outcome(Utf8JsonWriter writer, string name, ShotOutcome? outcome)
    {
        if (outcome is null)
        {
            writer.WriteNull(name);
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteNumber("firstBallHit", outcome.FirstCollidedBall);
        writer.WriteBoolean("cushionHit", outcome.SideCollided);
        writer.WriteStartArray("pocketed");

        foreach (var pocketedBall in outcome.Pocketed)
        {
            writer.WriteNumberValue(pocketedBall);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("balls");

        foreach (var position in outcome.Balls)
        {
            writer.WriteStringValue(position.ToString());
        }

        writer.WriteEndArray();
        writer.WriteStartArray("raw");

        foreach (var rawPosition in outcome.Balls)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(rawPosition.Index);
            writer.WriteNumberValue(rawPosition.X.Raw);
            writer.WriteNumberValue(rawPosition.Y.Raw);
            writer.WriteNumberValue(rawPosition.Slot);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Lines(Utf8JsonWriter writer, string name, IReadOnlyList<string> lines)
    {
        writer.WriteStartArray(name);

        foreach (var line in lines)
        {
            writer.WriteStringValue(line);
        }

        writer.WriteEndArray();
    }

    /// <summary>Reads a file written by <see cref="Write"/>.</summary>
    /// <exception cref="InvalidDataException">The file isn't a shot recorder export, or a shot can't be restored.</exception>
    public static List<ShotCapture> Read(ReadOnlySpan<byte> data)
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(data.ToArray());
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Not a JSON file: {exception.Message}", exception);
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("format", out var format) || format.GetString() != Format)
            {
                throw new InvalidDataException("Not a YPool shot recorder file.");
            }

            if (root.GetProperty("version").GetInt32() > Version)
            {
                throw new InvalidDataException("This file was written by a newer YPool.");
            }

            var result = new List<ShotCapture>();

            foreach (var shot in root.GetProperty("shots").EnumerateArray())
            {
                result.Add(ReadShot(shot));
            }

            return result;
        }
    }

    private static ShotCapture ReadShot(JsonElement shot)
    {
        var number = shot.GetProperty("number").GetInt64();

        try
        {
            var properties = new Dictionary<string, string>();

            foreach (var property in shot.GetProperty("properties").EnumerateObject())
            {
                properties[property.Name] = property.Value.GetString() ?? "";
            }

            var seats = shot.GetProperty("seats").GetInt32();
            var strikeElement = shot.GetProperty("strike");
            var strike = new StrikeInfo(strikeElement.GetProperty("turn").GetInt32(), strikeElement.GetProperty("ball").GetInt32(), RawPoint(strikeElement.GetProperty("cueTip")),
                RawPoint(strikeElement.GetProperty("english")), RawPoint(strikeElement.GetProperty("firstContactHint")), strikeElement.GetProperty("hintBall").GetInt32());
            var values = new Dictionary<string, long>();

            foreach (var stateProperty in shot.GetProperty("stateBefore").EnumerateObject())
            {
                values[stateProperty.Name] = stateProperty.Value.GetInt64();
            }

            var scratch = new PoolGame(new PoolContext(() => 0.0));
            scratch.Initialize(properties, new NullPoolHandler(), seats);
            scratch.Setup();
            var before = PoolSnapshot.FromNamed(scratch, values, missingAsZero: true);
            var capture = new ShotCapture(number, DateTime.Parse(shot.GetProperty("timeUtc").GetString()!, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind), shot.GetProperty("table").GetInt32(), properties, seats, strike, before,
                shot.GetProperty("rulesBefore").GetString() ?? "")
            {
                Shooter = shot.GetProperty("shooter").ValueKind == JsonValueKind.String ? shot.GetProperty("shooter").GetString() : null,
                Mine = shot.GetProperty("mine").GetBoolean(),
                SmoothMotion = shot.GetProperty("smoothMotion").GetBoolean(),
                Interrupted = shot.GetProperty("interrupted").GetBoolean(),
                ServerBeforeLocalStop = shot.GetProperty("serverBeforeLocalStop").GetBoolean(),
                LocalTicks = shot.TryGetProperty("localTicks", out var localTicks) ? localTicks.GetInt32() : null,
                Local = ReadOutcome(shot.GetProperty("local")),
                Server = ReadOutcome(shot.GetProperty("server")),
                RulesAfter = shot.TryGetProperty("rulesAfter", out var rulesAfter) ? rulesAfter.GetString() : null,
                MovedSinceLastResult = shot.TryGetProperty("movedSinceLastResult", out var moved)
                    ? moved.EnumerateArray().Select(movedBall => movedBall.GetString() ?? "").ToList() : [],
            };

            if (shot.TryGetProperty("requested", out var requested))
            {
                capture.Requested = new ShotRequest(strike.Index, RawPoint(requested.GetProperty("cueTip")), RawPoint(requested.GetProperty("english")),
                    RawPoint(requested.GetProperty("firstContactHint")), requested.GetProperty("hintBall").GetInt32(), requested.GetProperty("power").GetInt32());
            }

            return capture;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException or InvalidDataException)
        {
            throw new InvalidDataException($"Shot {number} can't be read: {exception.Message}", exception);
        }
    }

    private static YIPoint RawPoint(JsonElement point) => new(Fixed.FromRaw(point.GetProperty("rawX").GetInt32()), Fixed.FromRaw(point.GetProperty("rawY").GetInt32()));

    private static ShotOutcome? ReadOutcome(JsonElement outcome)
    {
        if (outcome.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var balls = outcome.GetProperty("raw").EnumerateArray()
            .Select(rawBall => new BallPosition(rawBall[0].GetInt32(), Fixed.FromRaw(rawBall[1].GetInt32()), Fixed.FromRaw(rawBall[2].GetInt32()), rawBall[3].GetInt32()))
            .ToArray();
        var pocketed = outcome.GetProperty("pocketed").EnumerateArray().Select(pocketedBall => pocketedBall.GetInt32()).ToArray();
        var first = outcome.GetProperty("firstBallHit").GetInt32();

        return new ShotOutcome(first >= 0, outcome.GetProperty("cushionHit").GetBoolean(), first, pocketed, balls);
    }

    /// <summary>A plain-text summary of one shot (what the recorder window shows).</summary>
    public static string Describe(ShotCapture capture, ShotReplay? replay = null)
    {
        var before = capture.RestoreBefore();
        var ball = before.GetBall(capture.Strike.Index);
        var builder = new StringBuilder();

        builder.Append(CultureInfo.InvariantCulture, $"Shot {capture.Number}, table {capture.Table} ({capture.GameType}), {capture.TimeUtc.ToLocalTime():HH:mm:ss}: ");
        builder.Append(capture.Mine ? "you" : capture.Shooter ?? $"seat {capture.Strike.Turn + 1}");
        builder.AppendLine();

        builder.Append(CultureInfo.InvariantCulture,
            $"Ball {capture.Strike.Index}, angle {capture.Strike.AngleDegrees(ball):0.0}°, power {capture.Strike.Power(ball):0.0}, ");
        builder.Append(CultureInfo.InvariantCulture,
            $"English ({capture.Strike.EnglishOffset.X.ToDouble():0.0}, {capture.Strike.EnglishOffset.Y.ToDouble():0.0})");

        if (capture.Strike.FirstContact.X != Fixed.Zero)
        {
            builder.Append(CultureInfo.InvariantCulture, $", aiming at ball {capture.Strike.HintBall}");
        }

        builder.AppendLine();

        if (capture.MovedSinceLastResult.Count > 0)
        {
            builder.AppendLine("Balls moved here after the server's last result, so the tables and the server no longer all agree: "
                + $"{string.Join("; ", capture.MovedSinceLastResult.Take(3))}{(capture.MovedSinceLastResult.Count > 3 ? "; ..." : "")}");
        }

        if (capture.Local is null)
        {
            builder.AppendLine(capture.ServerBeforeLocalStop ? "The server's result arrived before the balls stopped here."
                : capture.Interrupted ? "Interrupted before the balls stopped." : "Balls still moving.");
        }
        else
        {
            builder.AppendLine(Summary("Result", capture.Local, capture.LocalTicks));
        }

        if (capture.Server is not null)
        {
            var differences = capture.ServerDifferences;
            builder.AppendLine(differences.Count == 0 ? "The server agreed." : $"The server's result differs: {string.Join("; ", differences.Take(3))}{(differences.Count > 3 ? "; ..." : "")}");
        }

        if (replay is not null)
        {
            var suspicious = replay.Suspicious.ToList();
            builder.AppendLine(suspicious.Count == 0
                ? "Replay: no ball moved without its velocity carrying it there."
                : $"Replay found {suspicious.Count} suspicious move(s): {string.Join("; ", suspicious.Take(2))}");
        }

        return builder.ToString().TrimEnd();
    }

    private static string Summary(string label, ShotOutcome outcome, int? ticks)
    {
        var builder = new StringBuilder(label);
        builder.Append(": ");
        builder.Append(outcome.FirstCollidedBall >= 0 ? $"first hit ball {outcome.FirstCollidedBall}" : "no ball hit");
        builder.Append(outcome.Pocketed.Length > 0 ? $", pocketed {string.Join(", ", outcome.Pocketed)}" : ", nothing pocketed");

        if (ticks is { } tickCount)
        {
            builder.Append(CultureInfo.InvariantCulture, $", {tickCount * 15 / 1000.0:0.0} s");
        }

        return builder.ToString();
    }
}
