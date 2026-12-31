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
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Room;

/// <summary>
/// Reads and writes recorded shots as a JSON file (<c>"format": "ypool-shots"</c>). Each shot has a readable part,
/// with the shot in plain units, how it ended here and at the server and where they differ, and what a replay found, plus the
/// exact table before the shot (<c>before</c>), from which it can be replayed bit for bit. Positions are pixels on the table;
/// the raw 16.16 fixed-point values are kept as well.
/// </summary>
public static class ShotCaptureFile
{
    public const string Format = "ypool-shots";

    /// <summary>
    /// 3: the table before the shot is as the proved code has it (<see cref="ShotTable"/>), and the server's result is where the
    /// balls are once the shot has been judged. (Up to version 2: <see cref="FormerShot"/>.)
    /// 2: a strike is as it was aimed, from the ball's centre. (In version 1 the cue tip was a place on the table, pulled back
    /// further on a break if it got the extra power.)
    /// </summary>
    public const int Version = 3;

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
                + "(65536 = 1 px). 'local' is this client's own simulation, 'server' where the server then had the balls, with "
                + "those that the rules put back ('putBack') on their spots, 'replay' the shot played again from 'before', the "
                + "exact table before the strike. Suspicious events are balls moved without their velocity carrying them there.");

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
        var replay = capture.Replay(recordFrames: includeFrames);

        writer.WriteStartObject();
        writer.WriteNumber("number", capture.Number);
        writer.WriteString("timeUtc", capture.TimeUtc.ToString("o", CultureInfo.InvariantCulture));
        writer.WriteNumber("table", capture.Table);
        writer.WriteString("game", capture.GameType);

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
        writer.WriteNumber("angleDegrees", Math.Round(capture.Strike.AngleDegrees(), 4));
        writer.WriteNumber("power", Math.Round(capture.Strike.Power(), 4));
        Point(writer, "tipFromBall", capture.Strike.Tip);
        Point(writer, "spin", capture.Strike.Offset);
        writer.WriteNumber("hintBall", capture.Strike.Hint);
        writer.WriteEndObject();

        writer.WriteString("rulesBefore", ShotReplay.Describe(capture.Before.Rules));
        Lines(writer, "ballsBefore", [.. BallPosition.AllOf(capture.RestoreBefore()).Select(position => position.ToString())]);

        writer.WriteBoolean("interrupted", capture.Interrupted);
        writer.WriteBoolean("serverBeforeLocalStop", capture.ServerBeforeLocalStop);

        if (capture.LocalTicks is { } localTicks)
        {
            writer.WriteNumber("localTicks", localTicks);
        }

        Outcome(writer, "local", capture.Local);
        Numbers(writer, "putBack", Enumerable.Range(0, Table.Count).Where(ball => BallSet.Has(capture.PutBack, ball)));

        if (capture.Server is { } server)
        {
            writer.WriteStartObject("server");
            Places(writer, server);
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNull("server");
        }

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

        if (replay.RulesAfter is { } rulesAfter)
        {
            writer.WriteString("rules", ShotReplay.Describe(rulesAfter));
        }

        if (replay.Outcome is not null && capture.Local is not null)
        {
            Lines(writer, "differencesFromLocal", replay.Outcome.Differences(capture.Local));
        }

        if (replay.Outcome is not null && capture.Server is not null)
        {
            Lines(writer, "differencesFromServer", capture.DifferencesFromServer(replay.Outcome, replay.PutBack));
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

        writer.WriteStartObject("before");
        WriteTable(writer, capture.Before);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteTable(Utf8JsonWriter writer, ShotTable table)
    {
        var (settings, rules, balls, rail) = table;
        writer.WriteBoolean("nineBall", settings.Kind == GameKind.NineBall);
        writer.WriteBoolean("training", settings.Training);
        writer.WriteBoolean("rated", settings.Rated);
        writer.WriteNumber("timer", settings.Timer);
        writer.WriteBoolean("forfeits", settings.Forfeits);
        writer.WriteNumber("turn", rules.Turn);
        writer.WriteNumber("group0", (int)rules.Group0);
        writer.WriteBoolean("ballInHand", rules.BallInHand);
        writer.WriteNumber("calledPocket", rules.CalledPocket);
        Numbers(writer, "fouls", [rules.Fouls0, rules.Fouls1]);
        writer.WriteNumber("breakPower", balls.Deal.Power);
        writer.WriteStartArray("balls");

        for (var ball = 0; ball < Table.Count; ball++)
        {
            Numbers(writer, null, [balls.Balls[ball].Place.X, balls.Balls[ball].Place.Y, balls.Balls[ball].Pocket]);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("racked");

        for (var ball = 0; ball < Table.Count; ball++)
        {
            Numbers(writer, null, [balls.Racked[ball].Place.X, balls.Racked[ball].Place.Y, balls.Racked[ball].Pocket]);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("rail");

        for (var number = 0; number < rail.Out; number++)
        {
            Numbers(writer, null, [rail.Line[number].Ball, rail.Line[number].X]);
        }

        writer.WriteEndArray();
        Numbers(writer, "railWaiting", Enumerable.Range(0, rail.Waiting).Select(number => table.Rail.Queue[number]));
        writer.WriteNumber("railTicks", rail.Ticks);
    }

    private static void Numbers(Utf8JsonWriter writer, string? name, IEnumerable<int> numbers)
    {
        if (name is null)
        {
            writer.WriteStartArray();
        }
        else
        {
            writer.WriteStartArray(name);
        }

        foreach (var number in numbers)
        {
            writer.WriteNumberValue(number);
        }

        writer.WriteEndArray();
    }

    private static void Point(Utf8JsonWriter writer, string name, Vec point)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("x", Math.Round(Fixed.FromRaw(point.X).ToDouble(), 4));
        writer.WriteNumber("y", Math.Round(Fixed.FromRaw(point.Y).ToDouble(), 4));
        writer.WriteNumber("rawX", point.X);
        writer.WriteNumber("rawY", point.Y);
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
        Numbers(writer, "pocketed", outcome.Pocketed);
        Places(writer, outcome.Balls);
        writer.WriteEndObject();
    }

    private static void Places(Utf8JsonWriter writer, IReadOnlyList<BallPosition> places)
    {
        Lines(writer, "balls", [.. places.Select(place => place.ToString())]);
        writer.WriteStartArray("raw");

        foreach (var place in places)
        {
            Numbers(writer, null, [place.Index, place.X.Raw, place.Y.Raw, place.Slot]);
        }

        writer.WriteEndArray();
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
        try
        {
            return ReadFile(data);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"The file is damaged: {exception.Message}", exception);
        }
    }

    private static List<ShotCapture> ReadFile(ReadOnlySpan<byte> data)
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

            var version = root.GetProperty("version").GetInt32();

            if (version > Version)
            {
                throw new InvalidDataException("This file was written by a newer YPool.");
            }

            var result = new List<ShotCapture>();

            foreach (var shot in root.GetProperty("shots").EnumerateArray())
            {
                result.Add(ReadShot(shot, version));
            }

            return result;
        }
    }

    private static ShotCapture ReadShot(JsonElement shot, int version)
    {
        var number = shot.GetProperty("number").GetInt64();

        try
        {
            var before = version < 3 ? ReadFormer(shot) : ReadTable(shot.GetProperty("before"));
            var strike = version == 1 ? ReadFirstStrike(shot, new ShownGame(before, new NullEngineHandler())) : ReadStrike(shot.GetProperty("strike"));
            var capture = new ShotCapture(
                number,
                DateTime.Parse(shot.GetProperty("timeUtc").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                shot.GetProperty("table").GetInt32(),
                before,
                strike)
            {
                Shooter = shot.GetProperty("shooter").ValueKind == JsonValueKind.String ? shot.GetProperty("shooter").GetString() : null,
                Mine = shot.GetProperty("mine").GetBoolean(),
                SmoothMotion = shot.GetProperty("smoothMotion").GetBoolean(),
                Interrupted = shot.GetProperty("interrupted").GetBoolean(),
                ServerBeforeLocalStop = shot.GetProperty("serverBeforeLocalStop").GetBoolean(),
                LocalTicks = shot.TryGetProperty("localTicks", out var localTicks) ? localTicks.GetInt32() : null,
                Local = ReadOutcome(shot.GetProperty("local")),
                PutBack = shot.TryGetProperty("putBack", out var putBack)
                    ? putBack.EnumerateArray().Aggregate(BallSet.None, (balls, ball) => BallSet.Either(balls, BallSet.Only(ball.GetInt32()))) : BallSet.None,
                Server = shot.GetProperty("server") is { ValueKind: not JsonValueKind.Null } server ? ReadPlaces(server) : null,
                RulesAfter = shot.TryGetProperty("rulesAfter", out var rulesAfter) ? rulesAfter.GetString() : null,
                MovedSinceLastResult = shot.TryGetProperty("movedSinceLastResult", out var moved)
                    ? moved.EnumerateArray().Select(movedBall => movedBall.GetString() ?? "").ToList() : [],
            };

            return capture;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException or InvalidDataException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"Shot {number} can't be read: {exception.Message}", exception);
        }
    }

    private static ShotTable ReadFormer(JsonElement shot) => new FormerShot(
        shot.GetProperty("properties").EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString() ?? ""),
        shot.GetProperty("stateBefore").EnumerateObject().ToDictionary(value => value.Name, value => value.Value.GetInt64())).Read();

    private static ShotTable ReadTable(JsonElement table)
    {
        var settings = new TableSettings(
            table.GetProperty("nineBall").GetBoolean() ? GameKind.NineBall : GameKind.EightBall,
            table.GetProperty("training").GetBoolean(),
            table.GetProperty("rated").GetBoolean(),
            table.GetProperty("timer").GetInt32(),
            table.GetProperty("forfeits").GetBoolean());
        var balls = ReadBalls(table.GetProperty("balls"));
        var fouls = table.GetProperty("fouls");
        var rules = PoolRules.Start(settings.Kind, settings.Training, 0) with
        {
            Phase = RulesPhase.Aiming,
            Turn = table.GetProperty("turn").GetInt32(),
            Group0 = (BallGroup)table.GetProperty("group0").GetInt32(),
            BallInHand = table.GetProperty("ballInHand").GetBoolean(),
            CalledPocket = table.GetProperty("calledPocket").GetInt32(),
            Fouls0 = fouls[0].GetInt32(),
            Fouls1 = fouls[1].GetInt32(),
            OnTable = Enumerable.Range(0, Table.Count).Where(ball => Table.IsInPlay(balls[ball])).Aggregate(BallSet.None, (set, ball) => BallSet.Either(set, BallSet.Only(ball))),
        };
        var deal = new Deal(default, default, default, table.GetProperty("breakPower").GetInt32());
        var stroke = new Stroke(new Boost(false, false, Fix.One), Reports.Nothing(), PoolRules.CueBall, 0);

        return new ShotTable(settings, rules, new TableBalls(balls, ReadBalls(table.GetProperty("racked")), deal, stroke), ReadRail(table));
    }

    private static Balls ReadBalls(JsonElement places)
    {
        var balls = default(Balls);

        for (var ball = 0; ball < Table.Count; ball++)
        {
            var pocket = places[ball][2].GetInt32();

            if (pocket is < Table.InPlay or > Table.Absent)
            {
                throw new InvalidDataException($"There is no pocket {pocket}.");
            }

            balls[ball] = WholeShot.Resting(new Vec(places[ball][0].GetInt32(), places[ball][1].GetInt32())) with { Pocket = pocket };
        }

        return balls;
    }

    private static RailState ReadRail(JsonElement table)
    {
        var line = default(RailLine);
        var queue = default(RailQueue);
        var count = 0;
        var waiting = 0;

        foreach (var ball in table.GetProperty("rail").EnumerateArray())
        {
            line[count++] = new RailBall(ball[0].GetInt32(), ball[1].GetInt32());
        }

        foreach (var ball in table.GetProperty("railWaiting").EnumerateArray())
        {
            queue[waiting++] = ball.GetInt32();
        }

        return new RailState(line, count, queue, waiting, table.GetProperty("railTicks").GetInt32());
    }

    private static StrikeInfo ReadStrike(JsonElement strike) =>
        new(strike.GetProperty("turn").GetInt32(), strike.GetProperty("ball").GetInt32(), RawPoint(strike.GetProperty("tipFromBall")),
            RawPoint(strike.GetProperty("spin")), strike.GetProperty("hintBall").GetInt32());

    /// <summary>A version 1 strike (<see cref="FormerStrike"/>), from the shot as it was aimed if that was recorded too.</summary>
    private static StrikeInfo ReadFirstStrike(JsonElement shot, ShownGame before)
    {
        var strike = shot.GetProperty("strike");
        var aimed = shot.TryGetProperty("requested", out var requested);

        return FormerStrike.Read(before, strike.GetProperty("turn").GetInt32(), strike.GetProperty("ball").GetInt32(),
            RawPoint((aimed ? requested : strike).GetProperty("cueTip")), RawPoint(strike.GetProperty("english")), strike.GetProperty("hintBall").GetInt32(), aimed);
    }

    private static Vec RawPoint(JsonElement point) => new(point.GetProperty("rawX").GetInt32(), point.GetProperty("rawY").GetInt32());

    private static ShotOutcome? ReadOutcome(JsonElement outcome)
    {
        if (outcome.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var pocketed = outcome.GetProperty("pocketed").EnumerateArray().Select(pocketedBall => pocketedBall.GetInt32()).ToArray();

        return new ShotOutcome(outcome.GetProperty("cushionHit").GetBoolean(), outcome.GetProperty("firstBallHit").GetInt32(), pocketed, ReadPlaces(outcome));
    }

    private static BallPosition[] ReadPlaces(JsonElement places) =>
        [.. places.GetProperty("raw").EnumerateArray().Select(place => new BallPosition(place[0].GetInt32(), Fixed.FromRaw(place[1].GetInt32()), Fixed.FromRaw(place[2].GetInt32()), place[3].GetInt32()))];

    /// <summary>A plain-text summary of one shot (what the recorder window shows).</summary>
    public static string Describe(ShotCapture capture, ShotReplay? replay = null)
    {
        var builder = new StringBuilder();

        builder.Append(CultureInfo.InvariantCulture, $"Shot {capture.Number}, table {capture.Table} ({capture.GameType}), {capture.TimeUtc.ToLocalTime():HH:mm:ss}: ");
        builder.Append(capture.Mine ? "you" : capture.Shooter ?? $"seat {capture.Strike.Turn + 1}");
        builder.AppendLine();

        builder.Append(CultureInfo.InvariantCulture,
            $"Ball {capture.Strike.Index}, angle {capture.Strike.AngleDegrees():0.0}°, power {capture.Strike.Power():0.0}, ");
        builder.Append(CultureInfo.InvariantCulture,
            $"English ({Fixed.FromRaw(capture.Strike.Offset.X).ToDouble():0.0}, {Fixed.FromRaw(capture.Strike.Offset.Y).ToDouble():0.0})");

        if (capture.Strike.Hint >= 0)
        {
            builder.Append(CultureInfo.InvariantCulture, $", aiming at ball {capture.Strike.Hint}");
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
