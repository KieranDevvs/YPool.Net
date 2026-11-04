using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using YPool.Common.Games;
using YPool.Common.Numerics;

namespace YPool.Common.Pool;

/// <summary>
/// The complete state of a <see cref="PoolGame"/>: every field the physics and rules read, including the hidden
/// vector caches and the engine's and balls' scratch vectors, which later physics depends on. A snapshot restored
/// into another game (same game type, its own <see cref="PoolContext"/>) continues bit for bit as the original
/// would have, which <see cref="PoolGame.Write"/> (positions only, fresh caches) does not guarantee.
/// <para>The state is gathered by walking the objects' fields, so new fields are included automatically. A field
/// of a type the walker doesn't know makes <see cref="Capture"/> throw (and the tests fail), so nothing is
/// silently left out. Not part of the state: handlers, back references, the game's table properties (a snapshot
/// is restored into a game initialised with the same properties), logs, the static table geometry, and the
/// context's <see cref="PoolContext.MathRandom"/> (used only to shuffle a rack and pick training pockets).</para>
/// </summary>
public sealed class PoolSnapshot
{
    private readonly byte[] _data;

    private PoolSnapshot(byte[] data, int values)
    {
        _data = data;
        ValueCount = values;
    }

    /// <summary>Number of values in the snapshot.</summary>
    public int ValueCount { get; }

    /// <summary>Size of the encoded snapshot in bytes.</summary>
    public int SizeBytes => _data.Length;

    /// <summary>The encoded snapshot (see <see cref="FromBytes"/>).</summary>
    public ReadOnlySpan<byte> Bytes => _data;

    public static PoolSnapshot FromBytes(ReadOnlySpan<byte> data)
    {
        var copy = data.ToArray();
        var count = 0;
        var position = 0;

        while (position < copy.Length)
        {
            ReadVarLong(copy, ref position);
            count++;
        }

        return new PoolSnapshot(copy, count);
    }

    /// <summary>Captures <paramref name="game"/>'s complete state.</summary>
    /// <exception cref="NotSupportedException">A field has a type the snapshot doesn't know how to capture.</exception>
    public static PoolSnapshot Capture(PoolGame game)
    {
        var io = new CaptureIO(withPaths: false);

        lock (game.Engine.SyncRoot)
        {
            new Walker(game, io).Run();
        }

        return new PoolSnapshot(io.Encode(), io.Count);
    }

    /// <summary>The state as named values (<c>ball[3].Vel.CachedCos</c> = …), in walk order.</summary>
    public static IReadOnlyList<KeyValuePair<string, long>> Describe(PoolGame game)
    {
        var io = new CaptureIO(withPaths: true);

        lock (game.Engine.SyncRoot)
        {
            new Walker(game, io).Run();
        }

        return io.Named;
    }

    /// <summary>
    /// Restores this state into <paramref name="game"/>, which must be initialised (and set up) with the same table
    /// properties and seat count as the captured game. Its handlers are kept.
    /// </summary>
    public void RestoreInto(PoolGame game)
    {
        var io = new SequentialRestoreIO(_data);

        lock (game.Engine.SyncRoot)
        {
            new Walker(game, io).Run();
        }

        if (!io.AtEnd)
        {
            throw new InvalidDataException("The snapshot has more values than this game's state (different game type?).");
        }
    }

    /// <summary>
    /// Restores named values (as produced by <see cref="Describe"/>) into <paramref name="game"/>. With
    /// <paramref name="missingAsZero"/>, values left out are zero (files may omit them to stay small).
    /// </summary>
    /// <exception cref="InvalidDataException">A value the game's state needs is missing.</exception>
    public static void Restore(PoolGame game, IReadOnlyDictionary<string, long> values, bool missingAsZero = false)
    {
        var io = new NamedRestoreIO(values, missingAsZero);

        lock (game.Engine.SyncRoot)
        {
            new Walker(game, io).Run();
        }
    }

    /// <summary>Captures the state restored from named values, as a snapshot.</summary>
    public static PoolSnapshot FromNamed(PoolGame scratch, IReadOnlyDictionary<string, long> values, bool missingAsZero = false)
    {
        Restore(scratch, values, missingAsZero);
        return Capture(scratch);
    }

    // ---- encoding: zigzag varints ----

    private static void WriteVarLong(List<byte> output, long value)
    {
        var encoded = (ulong)((value << 1) ^ (value >> 63));

        while (encoded >= 0x80)
        {
            output.Add((byte)(encoded | 0x80));
            encoded >>= 7;
        }

        output.Add((byte)encoded);
    }

    private static long ReadVarLong(byte[] data, ref int position)
    {
        ulong encoded = 0;
        var shift = 0;

        while (true)
        {
            if (position >= data.Length)
            {
                throw new InvalidDataException("Truncated snapshot.");
            }

            var nextByte = data[position++];
            encoded |= (ulong)(nextByte & 0x7f) << shift;

            if ((nextByte & 0x80) == 0)
            {
                break;
            }

            shift += 7;
        }

        return (long)(encoded >> 1) ^ -(long)(encoded & 1);
    }

    // ---- value sources and sinks ----

    /// <summary>
    /// Fields renamed since snapshots were first saved by name, by declaring type and current name: their former
    /// names, so files written before a rename still load (see <see cref="FromNamed"/>). Add a line when renaming a
    /// field (or auto-property) of a type the snapshot walks.
    /// </summary>
    private static readonly Dictionary<(Type Type, string Name), string> FormerNames = new()
    {
        [(typeof(EightBallSetup), "InitialPositions")] = "InitPositions",
        [(typeof(NineBallSetup), "InitialPositions")] = "InitPositions",
        [(typeof(PoolBall), "GameContext")] = "Ctx",
        [(typeof(PoolBall), "Roll")] = "WX",
        [(typeof(PoolBall), "SpinState")] = "H",
        [(typeof(PoolBall), "Unused")] = "O",
        [(typeof(PoolBall), "Velocity")] = "Vel",
        [(typeof(PoolBall), "_contactPoint")] = "_d",
        [(typeof(PoolBall), "_direction")] = "_c",
        [(typeof(PoolBall), "_firstContact")] = "_firstColl",
        [(typeof(PoolBall), "_hintBall")] = "_collBall",
        [(typeof(PoolBall), "_rollTransfer")] = "_u",
        [(typeof(PoolBall), "_unusedVector")] = "_h2",
        [(typeof(PoolBall), "_velocityBeforeCollision")] = "_a",
        [(typeof(PoolBall), "_velocityTransfer")] = "_v",
        [(typeof(PoolBall), "_workVector")] = "_w",
        [(typeof(PoolContext), "BallParametersLoaded")] = "BallParamsLoaded",
        [(typeof(PoolContext), "CushionRollLossFactor")] = "N6",
        [(typeof(PoolContext), "CushionSpinFactor")] = "N8",
        [(typeof(PoolContext), "SlideFrictionFactor")] = "N04",
        [(typeof(PoolContext), "SpinTransferFactor")] = "N03",
        [(typeof(PoolEngine), "RailEndX")] = "N470",
        [(typeof(PoolEngine), "RailRollSpeed")] = "N5",
        [(typeof(PoolEngine), "RailStartX")] = "N60",
        [(typeof(PoolEngine), "RailY")] = "N317",
        [(typeof(PoolEngine), "Zero")] = "N0",
        [(typeof(PoolEngine), "_collidedAVelocity")] = "_v1",
        [(typeof(PoolEngine), "_collidedBVelocity")] = "_v2",
        [(typeof(PoolGame), "Automatic")] = "Automat",
        [(typeof(PoolGame), "InitialAimState")] = "AimStateInit",
        [(typeof(PoolGame), "TurnNumber")] = "TurnNum",
        [(typeof(PoolGame), "_cueTip")] = "_cueDist",
        [(typeof(PoolGame), "_englishOffset")] = "_englishDist",
        [(typeof(PoolGame), "_firstContact")] = "_firstColl",
        [(typeof(PoolGame), "_hintBall")] = "_collBall",
        [(typeof(TableGeometry), "AimBallInitialArea")] = "AimBallInitArea",
        [(typeof(TableGeometry), "AimBallInitialPoint")] = "AimBallInitPoint",
        [(typeof(TrainingSetup), "InitialPositions")] = "InitPositions",
        [(typeof(YILine), "_distanceToEnd")] = "_b",
        [(typeof(YILine), "_distanceToStart")] = "_c",
        [(typeof(YILine), "_lineLength")] = "_a",
    };

    private abstract class StateIO
    {
        public abstract bool Restoring { get; }

        /// <summary>Capturing: records <paramref name="current"/> and returns it. Restoring: returns the stored value.</summary>
        public abstract long Value(string path, long current);

        /// <summary>
        /// The walk entered the field at <paramref name="path"/> (in <paramref name="parentPath"/>), whose former
        /// name, if it was renamed, is <paramref name="formerName"/>.
        /// </summary>
        public virtual void EnterField(string parentPath, string path, string name, string? formerName)
        {
        }
    }

    private sealed class CaptureIO(bool withPaths) : StateIO
    {
        private readonly List<byte> _bytes = new(4096);

        public List<KeyValuePair<string, long>> Named { get; } = [];

        public int Count { get; private set; }

        public override bool Restoring => false;

        public override long Value(string path, long current)
        {
            Count++;

            if (withPaths)
            {
                Named.Add(KeyValuePair.Create(path, current));
            }
            else
            {
                WriteVarLong(_bytes, current);
            }

            return current;
        }

        public byte[] Encode() => [.. _bytes];
    }

    private sealed class SequentialRestoreIO(byte[] data) : StateIO
    {
        private int _position;

        public bool AtEnd => _position == data.Length;

        public override bool Restoring => true;

        public override long Value(string path, long current)
        {
            if (_position >= data.Length)
            {
                throw new InvalidDataException($"The snapshot ends before {path} (different game type?).");
            }

            return ReadVarLong(data, ref _position);
        }
    }

    private sealed class NamedRestoreIO(IReadOnlyDictionary<string, long> values, bool missingAsZero) : StateIO
    {
        /// <summary>Field paths whose spelling in older files differs (a field on the way was renamed).</summary>
        private readonly Dictionary<string, string> _formerPaths = new(StringComparer.Ordinal);

        public override bool Restoring => true;

        public override long Value(string path, long current) =>
            values.TryGetValue(path, out var stored) || values.TryGetValue(FormerPath(path), out stored) ? stored
            : missingAsZero ? 0
            : throw new InvalidDataException($"Missing state value {path}");

        public override void EnterField(string parentPath, string path, string name, string? formerName)
        {
            var parent = FormerPath(parentPath);

            if (formerName is not null || parent != parentPath)
            {
                _formerPaths[path] = $"{parent}.{formerName ?? name}";
            }
        }

        /// <summary>
        /// <paramref name="path"/> as an older file spells it: the longest field path it starts with that was
        /// renamed, then the rest (an index or a reference marker) unchanged.
        /// </summary>
        private string FormerPath(string path)
        {
            for (var end = path.Length; end > 0; end = path.LastIndexOfAny(['.', '[', '#'], end - 1))
            {
                if (_formerPaths.TryGetValue(path[..end], out var former))
                {
                    return $"{former}{path[end..]}";
                }
            }

            return path;
        }
    }

    // ---- the walk ----

    private sealed class Walker(PoolGame game, StateIO io)
    {
        private const int Null = 0;
        private const int Owned = 1;
        private const int BallRef = 2;
        private const int PocketRef = 3;
        private const int ObstacleRef = 4;

        /// <summary>The same object as an earlier one in the walk (followed by its number).</summary>
        private const int Alias = 5;

        /// <summary>An owned object of <see cref="ValueObjectList"/>[kind - OwnedOfType] (not the field's declared type).</summary>
        private const int OwnedOfType = 10;

        private static readonly Dictionary<Type, FieldInfo[]> FieldCache = [];

        /// <summary>Small value objects that belong to their holder and are captured field by field.</summary>
        private static readonly Type[] ValueObjectList =
        [
            typeof(YIVector), typeof(Vel), typeof(YIPoint), typeof(YRectangle), typeof(LineSegment), typeof(YILine),
            typeof(YLine), typeof(YPoint), typeof(IntBuffer), typeof(ByteArrayData), typeof(TurnRandom),
            // New types go at the end: a snapshot stores the index.
            typeof(FixedRectangle),
        ];

        private static readonly HashSet<Type> ValueObjects = [.. ValueObjectList];

        // Owned objects in walk order, so an object reached twice is restored as one object.
        private readonly Dictionary<object, int> _seen = new(ReferenceEqualityComparer.Instance);
        private readonly List<object> _restored = [];

        /// <summary>References that aren't state: handlers, owners, shared geometry, logs, the table properties.</summary>
        private static bool IsSkipped(Type type) =>
            typeof(Delegate).IsAssignableFrom(type)
            || type == typeof(object)
            || type == typeof(PoolContext) || type == typeof(PoolGame) || type == typeof(PoolEngine) || type == typeof(TableGeometry)
            || type == typeof(ShotResult) || type == typeof(Obstacle[]) || type == typeof(Pocket[])
            || type == typeof(List<string>) || type == typeof(Dictionary<string, int>) || type == typeof(Dictionary<string, string>)
            || type == typeof(IPoolHandler) || type == typeof(IGameHandler) || type == typeof(IPoolEngineHandler)
            || type == typeof(IPoolParams) || type == typeof(ISetup);

        private const DynamicallyAccessedMemberTypes AllFields = DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.NonPublicFields;

        // The walk reads these types' fields by reflection: keep them all in trimmed builds.
        [DynamicDependency(AllFields, typeof(PoolGame))]
        [DynamicDependency(AllFields, typeof(Game))]
        [DynamicDependency(AllFields, typeof(PoolBall))]
        [DynamicDependency(AllFields, typeof(YIPoint))]
        [DynamicDependency(AllFields, typeof(YIVector))]
        [DynamicDependency(AllFields, typeof(Vel))]
        [DynamicDependency(AllFields, typeof(PoolEngine))]
        [DynamicDependency(AllFields, typeof(PoolContext))]
        [DynamicDependency(AllFields, typeof(PoolSetup))]
        [DynamicDependency(AllFields, typeof(EightBallSetup))]
        [DynamicDependency(AllFields, typeof(NineBallSetup))]
        [DynamicDependency(AllFields, typeof(TrainingSetup))]
        [DynamicDependency(AllFields, typeof(NineBallTrainingSetup))]
        [DynamicDependency(AllFields, typeof(YRectangle))]
        [DynamicDependency(AllFields, typeof(LineSegment))]
        [DynamicDependency(AllFields, typeof(YILine))]
        [DynamicDependency(AllFields, typeof(YLine))]
        [DynamicDependency(AllFields, typeof(YPoint))]
        [DynamicDependency(AllFields, typeof(IntBuffer))]
        [DynamicDependency(AllFields, typeof(ByteArrayData))]
        [DynamicDependency(AllFields, typeof(TurnRandom))]
        [DynamicDependency(AllFields, typeof(FixedRectangle))]
        public void Run()
        {
            Fields(game, "game");
            Fields(game.Rules, "rules");
            Fields(game.Engine, "engine");
            var balls = game.Balls;
            var count = io.Value("balls", balls.Length);

            if (count != balls.Length)
            {
                throw new InvalidDataException($"The snapshot has {count} balls, this game {balls.Length} (different game type?).");
            }

            for (var i = 0; i < balls.Length; i++)
            {
                Fields(balls[i], $"ball[{i.ToString(CultureInfo.InvariantCulture)}]");
            }

            Fields(game.Context, "context");
        }

        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Only the game's own types are walked, and the DynamicDependency attributes on the walk keep all their fields.")]
        private static FieldInfo[] FieldsOf(Type type)
        {
            lock (FieldCache)
            {
                if (FieldCache.TryGetValue(type, out var cached))
                {
                    return cached;
                }

                var chain = new List<Type>();

                for (var currentType = type; currentType is not null && currentType != typeof(object); currentType = currentType.BaseType)
                {
                    chain.Insert(0, currentType);
                }

                var fields = chain
                    .SelectMany(chainType => chainType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    .ToArray();
                FieldCache[type] = fields;

                return fields;
            }
        }

        private static string NameOf(FieldInfo field)
        {
            var name = field.Name;

            // Auto-property backing fields: "<Balls>k__BackingField" -> "Balls".
            if (name.StartsWith('<'))
            {
                name = name[1..name.IndexOf('>')];
            }

            return name;
        }

        private void Fields(object owner, string path)
        {
            foreach (var field in FieldsOf(owner.GetType()))
            {
                var name = NameOf(field);
                var fieldPath = $"{path}.{name}";
                io.EnterField(path, fieldPath, name, FormerNames.GetValueOrDefault((field.DeclaringType!, name)));
                Field(owner, field, fieldPath);
            }
        }

        private void Field(object owner, FieldInfo field, string path)
        {
            var type = field.FieldType;

            if (IsSkipped(type))
            {
                return;
            }

            var current = field.GetValue(owner);

            if (IsScalar(type))
            {
                var value = io.Value(path, ToLong(current!));

                if (io.Restoring)
                {
                    field.SetValue(owner, FromLong(value, type));
                }

                return;
            }

            var restored = Reference(type, current, path);

            if (io.Restoring && !ReferenceEquals(restored, current))
            {
                field.SetValue(owner, restored);
            }
        }

        /// <summary>A reference-typed value: returns the (possibly new) value to store when restoring.</summary>
        private object? Reference(Type declared, object? current, string path)
        {
            if (declared == typeof(PoolBall) || declared == typeof(Obstacle) || declared == typeof(Pocket))
            {
                return Single(declared, current, path);
            }

            if (ValueObjects.Contains(declared))
            {
                return Single(declared, current, path);
            }

            if (declared == typeof(PoolBall[]))
            {
                return BallArray((PoolBall[]?)current, path);
            }

            if (declared == typeof(List<PoolBall>))
            {
                BallList((List<PoolBall>)current!, path);
                return current;
            }

            if (declared.IsArray && IsScalar(declared.GetElementType()!))
            {
                return ScalarArray((Array?)current, declared.GetElementType()!, path);
            }

            if (declared.IsArray && ValueObjects.Contains(declared.GetElementType()!))
            {
                return ObjectArray((Array?)current, declared.GetElementType()!, path);
            }

            throw new NotSupportedException($"PoolSnapshot cannot capture {path} of type {declared}.");
        }

        /// <summary>One object reference: null, a ball, a pocket, an obstacle, or an owned value object.</summary>
        [UnconditionalSuppressMessage("Trimming", "IL2062", Justification = "Only the value-object types checked above are created; they're kept by the walk's DynamicDependency attributes, and no constructor runs.")]
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "As IL2062.")]
        private object? Single(Type declared, object? current, string path)
        {
            var kind = current switch
            {
                null => Null,
                PoolBall => BallRef,
                Pocket => PocketRef,
                Obstacle => ObstacleRef,
                _ when !io.Restoring && _seen.ContainsKey(current) => Alias,
                _ when current.GetType() == declared => Owned,
                _ when ValueObjectIndex(current.GetType()) is int valueIndex and >= 0 => OwnedOfType + valueIndex,
                _ => throw new NotSupportedException($"PoolSnapshot cannot capture {path} holding a {current.GetType()}."),
            };
            kind = (int)io.Value(path, kind);

            switch (kind)
            {
                case Null:
                    return null;
                case BallRef:
                    return BallAt(io.Value($"{path}#ball", current is PoolBall ball && !io.Restoring ? IndexOf(ball, path) : -1));
                case PocketRef:
                    return PocketAt(io.Value($"{path}#pocket", current is Pocket pocket && !io.Restoring ? pocket.Index : -1));
                case ObstacleRef:
                    return ObstacleAt(io.Value($"{path}#obstacle", current is Obstacle obstacle && !io.Restoring ? ObstacleIndex(obstacle, path) : -1));
                case Alias:
                    var id = io.Value($"{path}#same", io.Restoring ? -1 : _seen[current!]);

                    if (!io.Restoring)
                    {
                        return current;
                    }

                    return id >= 0 && id < _restored.Count ? _restored[(int)id]
                        : throw new InvalidDataException($"{path}: unknown shared object {id}.");
                default:
                    var type = kind == Owned ? declared
                        : kind >= OwnedOfType && kind - OwnedOfType < ValueObjectList.Length ? ValueObjectList[kind - OwnedOfType]
                        : throw new InvalidDataException($"{path}: unknown reference kind {kind}.");

                    if (!ValueObjects.Contains(type))
                    {
                        throw new InvalidDataException($"{path}: a {type.Name} must be a reference.");
                    }

                    if (!io.Restoring)
                    {
                        _seen[current!] = _seen.Count;
                        Fields(current!, path);

                        return current;
                    }

                    // Always a fresh object: the target's own may be shared with other state (even static tables,
                    // such as the 9-ball rack positions), which must not be overwritten. Every field is then set.
                    var target = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
                    _restored.Add(target);
                    Fields(target, path);
                    return target;
            }
        }

        private static int ValueObjectIndex(Type type) => Array.IndexOf(ValueObjectList, type);

        private PoolBall[]? BallArray(PoolBall[]? current, string path)
        {
            var length = io.Value(path, current is null ? -1 : current.Length);

            if (length < 0)
            {
                return null;
            }

            var target = current is not null && current.Length == length ? current : new PoolBall[length];

            for (var i = 0; i < length; i++)
            {
                var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
                var index = io.Value(itemPath, current is not null && i < current.Length && current[i] is not null ? IndexOf(current[i], itemPath) : -1);

                if (io.Restoring)
                {
                    var ball = BallAt(index);

                    if (!ReferenceEquals(target[i], ball))
                    {
                        target[i] = ball!;
                    }
                }
            }

            return target;
        }

        private void BallList(List<PoolBall> list, string path)
        {
            var count = io.Value(path, list.Count);
            var indexes = new long[count];

            for (var i = 0; i < count; i++)
            {
                var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
                indexes[i] = io.Value(itemPath, io.Restoring ? 0 : IndexOf(list[i], itemPath));
            }

            if (io.Restoring)
            {
                list.Clear();

                foreach (var index in indexes)
                {
                    list.Add(BallAt(index)!);
                }
            }
        }

        private Array? ScalarArray(Array? current, Type element, string path)
        {
            var length = io.Value(path, current is null ? -1 : current.Length);

            if (length < 0)
            {
                return null;
            }

            var target = current is not null && current.Length == length ? current : Array.CreateInstance(element, (int)length);

            for (var i = 0; i < length; i++)
            {
                var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
                var value = io.Value(itemPath, io.Restoring ? 0 : ToLong(current!.GetValue(i)!));

                if (io.Restoring)
                {
                    target.SetValue(FromLong(value, element), i);
                }
            }

            return target;
        }

        private Array? ObjectArray(Array? current, Type element, string path)
        {
            var length = io.Value(path, current is null ? -1 : current.Length);

            if (length < 0)
            {
                return null;
            }

            var target = current is not null && current.Length == length ? current : Array.CreateInstance(element, (int)length);

            for (var i = 0; i < length; i++)
            {
                var itemPath = $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]";
                var item = Single(element, target.GetValue(i), itemPath);

                if (io.Restoring)
                {
                    target.SetValue(item, i);
                }
            }

            return target;
        }

        private int IndexOf(PoolBall ball, string path)
        {
            var balls = game.Balls;

            for (var i = 0; i < balls.Length; i++)
            {
                if (ReferenceEquals(balls[i], ball))
                {
                    return i;
                }
            }

            throw new NotSupportedException($"PoolSnapshot: {path} refers to a ball that isn't one of the game's.");
        }

        private PoolBall? BallAt(long index) => index < 0 ? null : game.Balls[index];

        private int ObstacleIndex(Obstacle obstacle, string path)
        {
            var index = Array.IndexOf(game.Context.Geometry.Obstacles, obstacle);
            return index >= 0 ? index : throw new NotSupportedException($"PoolSnapshot: {path} refers to an unknown obstacle.");
        }

        private Obstacle? ObstacleAt(long index) => index < 0 ? null : game.Context.Geometry.Obstacles[index];

        private Pocket? PocketAt(long index) => index < 0 ? null : game.Context.Geometry.Pockets[index];

        // Fixed-point numbers are stored as their raw value, as when they were plain ints (old exports still load).
        private static bool IsScalar(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(Fixed) || type == typeof(Fixed64);

        private static long ToLong(object value) => value switch
        {
            bool flag => flag ? 1 : 0,
            Fixed fixedValue => fixedValue.Raw,
            Fixed64 wideFixedValue => wideFixedValue.Raw,
            int integer => integer,
            long longValue => longValue,
            short shortValue => shortValue,
            sbyte signedByte => signedByte,
            byte by => by,
            ushort us => us,
            uint ui => ui,
            char character => character,
            double doubleValue => BitConverter.DoubleToInt64Bits(doubleValue),
            float floatValue => BitConverter.SingleToInt32Bits(floatValue),
            Enum enumValue => Convert.ToInt64(enumValue, CultureInfo.InvariantCulture),
            _ => throw new NotSupportedException($"PoolSnapshot cannot capture a {value.GetType()}"),
        };

        private static object FromLong(long value, Type type)
        {
            if (type.IsEnum)
            {
                return Enum.ToObject(type, value);
            }

            if (type == typeof(Fixed))
            {
                return Fixed.FromRaw((int)value);
            }

            if (type == typeof(Fixed64))
            {
                return new Fixed64(value);
            }

            return Type.GetTypeCode(type) switch
            {
                TypeCode.Boolean => value != 0,
                TypeCode.Int32 => (int)value,
                TypeCode.Int64 => value,
                TypeCode.Int16 => (short)value,
                TypeCode.SByte => (sbyte)value,
                TypeCode.Byte => (byte)value,
                TypeCode.UInt16 => (ushort)value,
                TypeCode.UInt32 => (uint)value,
                TypeCode.Char => (char)value,
                TypeCode.Double => BitConverter.Int64BitsToDouble(value),
                TypeCode.Single => BitConverter.Int32BitsToSingle((int)value),
                _ => throw new NotSupportedException($"PoolSnapshot cannot restore a {type}"),
            };
        }
    }
}
