using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using YPool.Client.Core.Room;
using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Pool;

namespace YPool.Client.Core.Tests.Scenarios;

/// <summary>
/// Records everything the clients' UI could react to: every event of every <see cref="RoomClient"/> and
/// <see cref="PoolTableClient"/>, with its arguments, in the order raised, plus the state at chosen points. Nothing
/// here knows the wire format, so a transcript recorded on one protocol must come out the same on another.
/// <para>Events raised every engine step or clock tick (ball movement, redraws, collisions, the shot clock) are
/// folded into a running hash, written out before the next ordinary event, so the transcript stays readable while
/// still pinning every one of them.</para>
/// </summary>
internal sealed class EventTranscript
{
    private static readonly HashSet<string> Frequent = new(StringComparer.Ordinal)
    {
        nameof(PoolTableClient.Iterated),
        nameof(PoolTableClient.BallMoved),
        nameof(PoolTableClient.BallSetPosition),
        nameof(PoolTableClient.Collision),
        nameof(PoolTableClient.ClockTick),
    };

    private readonly StringBuilder _text = new();
    private readonly Func<long> _now;
    private int _frequentCount;
    private uint _frequentHash = 2166136261;

    public EventTranscript(Func<long> now) => _now = now;

    public override string ToString()
    {
        FlushFrequent();

        return _text.ToString();
    }

    /// <summary>Records every event of <paramref name="room"/>, and of each table it joins.</summary>
    public void Attach(string who, RoomClient room)
    {
        Subscribe(room, who);
        room.JoinedTable += table =>
        {
            // The transcripts were recorded on the physics before fuzzing: the clients' shots play as they did then.
            Server.Tests.RecordedPhysics.BeforeFuzzing(table.Pool.Context);
            Subscribe(table, $"{who} T{table.Number}");
        };
    }

    public void Note(string text)
    {
        FlushFrequent();
        _text.Append("## ").Append(text).Append('\n');
    }

    public void Line(string text)
    {
        FlushFrequent();
        _text.Append(text).Append('\n');
    }

    private void Subscribe(object source, string who)
    {
        foreach (var info in source.GetType().GetEvents(BindingFlags.Public | BindingFlags.Instance).OrderBy(eventInfo => eventInfo.Name, StringComparer.Ordinal))
        {
            var handlerType = info.EventHandlerType!;
            var parameters = handlerType.GetMethod("Invoke")!.GetParameters().Select(parameter => Expression.Parameter(parameter.ParameterType, parameter.Name)).ToArray();
            var args = Expression.NewArrayInit(typeof(object), parameters.Select(parameter => Expression.Convert(parameter, typeof(object))));
            var call = Expression.Call(Expression.Constant(this), typeof(EventTranscript).GetMethod(nameof(Raised), BindingFlags.NonPublic | BindingFlags.Instance)!,
                Expression.Constant(who), Expression.Constant(info.Name), args);
            info.AddEventHandler(source, Expression.Lambda(handlerType, call, parameters).Compile());
        }
    }

    private void Raised(string who, string name, object?[] args)
    {
        var line = new StringBuilder();
        line.Append(_now().ToString(CultureInfo.InvariantCulture)).Append(' ').Append(who).Append(' ').Append(name);

        foreach (var argument in args)
        {
            line.Append(' ').Append(Format(argument));
        }

        if (Frequent.Contains(name))
        {
            foreach (var character in line.ToString())
            {
                _frequentHash = (_frequentHash ^ character) * 16777619;
            }

            _frequentHash = (_frequentHash ^ '\n') * 16777619;
            _frequentCount++;

            return;
        }

        FlushFrequent();
        _text.Append(line).Append('\n');
    }

    private void FlushFrequent()
    {
        if (_frequentCount == 0)
        {
            return;
        }

        _text.Append(CultureInfo.InvariantCulture, $"   ~ {_frequentCount} frequent events, hash {_frequentHash:x8}\n");
        _frequentCount = 0;
        _frequentHash = 2166136261;
    }

    public static string Format(object? value) => value switch
    {
        null => "null",
        string text => Quote(text),
        bool flag => flag ? "true" : "false",
        Enum enumValue => enumValue.ToString(),
        Fixed number => number.Raw.ToString(CultureInfo.InvariantCulture),
        Player player => $"@{player.Name}",
        TableInfo table => $"T{table.Number}",
        PoolTableClient table => $"T{table.Number}",
        PoolBall ball => FormattableString.Invariant($"ball{ball.Index}({ball.X.Raw},{ball.Y.Raw},slot {ball.Slot})"),
        Vel velocity => FormattableString.Invariant($"vel({velocity.X.Raw},{velocity.Y.Raw})"),
        YIVector vector => FormattableString.Invariant($"v({vector.X.Raw},{vector.Y.Raw})"),
        YIPoint point => FormattableString.Invariant($"p({point.X.Raw},{point.Y.Raw})"),
        ShotResult result => FormatShotResult(result),
        ByteArrayData bytes => $"bytes[{string.Join(",", Enumerable.Range(0, bytes.Length).Select(index => bytes.ByteAt(index).ToString(CultureInfo.InvariantCulture)))}]",
        IConvertible convertible => convertible.ToString(CultureInfo.InvariantCulture),
        IDictionary<string, string> map => $"{{{string.Join(", ", map.Select(pair => $"{Quote(pair.Key)}={Quote(pair.Value)}"))}}}",
        IEnumerable items => $"[{string.Join(", ", items.Cast<object?>().Select(Format))}]",
        _ => $"<{value.GetType().Name}>",
    };

    public static string FormatShotResult(ShotResult result) =>
        FormattableString.Invariant($"result(collided {result.TurnCollided}, side {result.SideCollided}, first {result.FirstCollidedBall}, pocketed [{string.Join(",", Numbers(result.TurnPocketed))}], area [{string.Join(",", Numbers(result.TurnInArea))}])");

    private static IEnumerable<string> Numbers(IntBuffer buffer) =>
        Enumerable.Range(0, buffer.Count).Select(index => buffer[index].ToString(CultureInfo.InvariantCulture));

    /// <summary>A string with everything outside printable ASCII escaped, so any change to the text shows.</summary>
    public static string Quote(string text)
    {
        var builder = new StringBuilder(text.Length + 2).Append('"');

        foreach (var character in text)
        {
            if (character is >= ' ' and <= '~' and not '"' and not '\\')
            {
                builder.Append(character);
            }
            else
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
            }
        }

        return builder.Append('"').ToString();
    }
}
